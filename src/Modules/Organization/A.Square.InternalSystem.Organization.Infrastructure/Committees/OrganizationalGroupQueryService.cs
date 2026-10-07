using A.Square.InternalSystem.Organization.Application;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Organization.Infrastructure.Committees;

/// <summary>D-042: reads committees, their permission grants and members. Callers authorize before calling.</summary>
public sealed class OrganizationalGroupQueryService(IInternalSystemDbSession database) : IOrganizationalGroupQueryService
{
    public async Task<IReadOnlyList<PermissionDefinitionDto>> ListPermissionsAsync(
        CancellationToken cancellationToken = default) =>
        await database.Set<Permission>().AsNoTracking()
            .OrderBy(permission => permission.Module)
            .ThenBy(permission => permission.Code)
            .Select(permission => new PermissionDefinitionDto(
                permission.Code,
                permission.Module,
                permission.DisplayName,
                permission.Description))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<CommitteeSummaryDto>> ListAsync(CancellationToken cancellationToken = default)
    {
        var groups = await database.Set<OrganizationalGroup>().AsNoTracking()
            .Where(group => group.DeletedAt == null)
            .OrderByDescending(group => group.IsActive)
            .ThenBy(group => group.DisplayName)
            .ToListAsync(cancellationToken);
        var grants = await database.Set<OrganizationalGroupPermissionGrant>().AsNoTracking()
            .Where(grant => grant.RevokedAt == null)
            .Select(grant => new { grant.OrganizationalGroupId, grant.PermissionCode })
            .ToListAsync(cancellationToken);
        var memberCounts = await database.Set<OrganizationalGroupMembership>().AsNoTracking()
            .Where(membership => membership.EndedAt == null)
            .GroupBy(membership => membership.OrganizationalGroupId)
            .Select(group => new { GroupId = group.Key, Count = group.Count() })
            .ToDictionaryAsync(row => row.GroupId, row => row.Count, cancellationToken);

        return groups
            .Select(group => new CommitteeSummaryDto(
                group.Id,
                group.Code,
                group.DisplayName,
                group.Description,
                group.IsActive,
                group.IsSystem,
                grants.Where(grant => grant.OrganizationalGroupId == group.Id)
                    .Select(grant => grant.PermissionCode)
                    .Order(StringComparer.Ordinal)
                    .ToArray(),
                memberCounts.GetValueOrDefault(group.Id),
                group.CreatedAt,
                group.UpdatedAt,
                group.RowVersion))
            .ToArray();
    }

    public Task<CommitteeDetailDto?> GetAsync(Guid committeeId, CancellationToken cancellationToken = default) =>
        LoadDetailAsync(database, committeeId, cancellationToken);

    public async Task<Guid?> FindMemberEmployeeIdAsync(
        Guid committeeId,
        Guid membershipId,
        CancellationToken cancellationToken = default) =>
        await database.Set<OrganizationalGroupMembership>().AsNoTracking()
            .Where(membership => membership.Id == membershipId && membership.OrganizationalGroupId == committeeId)
            .Select(membership => (Guid?)membership.EmployeeId)
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<EmployeePermissionBreakdownDto?> GetEmployeePermissionsAsync(
        Guid employeeId,
        CancellationToken cancellationToken = default)
    {
        var exists = await database.Set<Employee>().AsNoTracking()
            .AnyAsync(employee => employee.Id == employeeId, cancellationToken);
        if (!exists)
        {
            return null;
        }

        var memberships = await (
                from membership in database.Set<OrganizationalGroupMembership>().AsNoTracking()
                join grp in database.Set<OrganizationalGroup>().AsNoTracking()
                    on membership.OrganizationalGroupId equals grp.Id
                where membership.EmployeeId == employeeId && membership.EndedAt == null && grp.DeletedAt == null
                orderby grp.DisplayName
                select new
                {
                    MembershipId = membership.Id,
                    membership.StartedAt,
                    GroupId = grp.Id,
                    grp.Code,
                    grp.DisplayName,
                    grp.IsActive,
                    grp.IsSystem,
                    grp.RowVersion,
                })
            .ToListAsync(cancellationToken);

        var groupIds = memberships.Select(row => row.GroupId).ToArray();
        var membershipIds = memberships.Select(row => row.MembershipId).ToArray();
        var groupGrants = await database.Set<OrganizationalGroupPermissionGrant>().AsNoTracking()
            .Where(grant => groupIds.Contains(grant.OrganizationalGroupId) && grant.RevokedAt == null)
            .Select(grant => new { grant.OrganizationalGroupId, grant.PermissionCode })
            .ToListAsync(cancellationToken);
        var memberGrants = await database.Set<OrganizationalGroupMembershipPermissionGrant>().AsNoTracking()
            .Where(grant => membershipIds.Contains(grant.OrganizationalGroupMembershipId) && grant.RevokedAt == null)
            .Select(grant => new { grant.OrganizationalGroupMembershipId, grant.PermissionCode })
            .ToListAsync(cancellationToken);

        var committees = memberships
            .Select(row => new EmployeeCommitteeAccessDto(
                row.GroupId,
                row.Code,
                row.DisplayName,
                row.IsActive,
                row.IsSystem,
                row.RowVersion,
                row.MembershipId,
                row.StartedAt,
                groupGrants.Where(grant => grant.OrganizationalGroupId == row.GroupId)
                    .Select(grant => grant.PermissionCode)
                    .Order(StringComparer.Ordinal)
                    .ToArray(),
                memberGrants.Where(grant => grant.OrganizationalGroupMembershipId == row.MembershipId)
                    .Select(grant => grant.PermissionCode)
                    .Order(StringComparer.Ordinal)
                    .ToArray()))
            .ToArray();

        return new EmployeePermissionBreakdownDto(
            employeeId,
            EmployeePermissionBreakdown.EffectiveCodes(committees),
            committees);
    }

    internal static async Task<CommitteeDetailDto?> LoadDetailAsync(
        IInternalSystemDbSession database,
        Guid committeeId,
        CancellationToken cancellationToken)
    {
        var group = await database.Set<OrganizationalGroup>().AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.Id == committeeId && candidate.DeletedAt == null, cancellationToken);
        if (group is null)
        {
            return null;
        }

        var groupGrants = await database.Set<OrganizationalGroupPermissionGrant>().AsNoTracking()
            .Where(grant => grant.OrganizationalGroupId == committeeId)
            .ToListAsync(cancellationToken);
        var activeCommitteeCodes = groupGrants
            .Where(grant => grant.RevokedAt == null)
            .Select(grant => grant.PermissionCode)
            .Order(StringComparer.Ordinal)
            .ToArray();

        var members = await (
                from membership in database.Set<OrganizationalGroupMembership>().AsNoTracking()
                join employee in database.Set<Employee>().AsNoTracking() on membership.EmployeeId equals employee.Id
                where membership.OrganizationalGroupId == committeeId && membership.EndedAt == null
                orderby employee.DisplayName
                select new
                {
                    membership.Id,
                    membership.EmployeeId,
                    employee.EmployeeNumber,
                    employee.DisplayName,
                    employee.EmploymentStatus,
                    membership.StartedAt,
                    membership.AssignedByEmployeeId,
                    membership.Reason,
                })
            .ToListAsync(cancellationToken);

        var allMembershipIds = await database.Set<OrganizationalGroupMembership>().AsNoTracking()
            .Where(membership => membership.OrganizationalGroupId == committeeId)
            .Select(membership => membership.Id)
            .ToListAsync(cancellationToken);
        var memberGrants = await database.Set<OrganizationalGroupMembershipPermissionGrant>().AsNoTracking()
            .Where(grant => allMembershipIds.Contains(grant.OrganizationalGroupMembershipId))
            .ToListAsync(cancellationToken);

        var memberDtos = members
            .Select(member =>
            {
                var memberCodes = memberGrants
                    .Where(grant => grant.OrganizationalGroupMembershipId == member.Id && grant.RevokedAt == null)
                    .Select(grant => grant.PermissionCode)
                    .Order(StringComparer.Ordinal)
                    .ToArray();
                return new CommitteeMemberDto(
                    member.Id,
                    member.EmployeeId,
                    member.EmployeeNumber,
                    member.DisplayName,
                    member.EmploymentStatus.ToString(),
                    member.StartedAt,
                    member.AssignedByEmployeeId,
                    member.Reason,
                    memberCodes,
                    group.IsActive
                        ? activeCommitteeCodes.Concat(memberCodes).Distinct(StringComparer.Ordinal)
                            .Order(StringComparer.Ordinal).ToArray()
                        : []);
            })
            .ToArray();

        var history = groupGrants
            .Select(grant => new CommitteePermissionGrantHistoryDto(
                grant.Id,
                null,
                grant.PermissionCode,
                grant.GrantedAt,
                grant.GrantedByEmployeeId,
                grant.RevokedAt,
                grant.RevokedByEmployeeId))
            .Concat(memberGrants.Select(grant => new CommitteePermissionGrantHistoryDto(
                grant.Id,
                grant.OrganizationalGroupMembershipId,
                grant.PermissionCode,
                grant.GrantedAt,
                grant.GrantedByEmployeeId,
                grant.RevokedAt,
                grant.RevokedByEmployeeId)))
            .OrderByDescending(entry => entry.RevokedAt ?? entry.GrantedAt)
            .ThenBy(entry => entry.PermissionCode, StringComparer.Ordinal)
            .ToArray();

        return new CommitteeDetailDto(
            group.Id,
            group.Code,
            group.DisplayName,
            group.Description,
            group.IsActive,
            group.IsSystem,
            activeCommitteeCodes,
            memberDtos,
            history,
            group.CreatedAt,
            group.UpdatedAt,
            group.RowVersion);
    }
}
