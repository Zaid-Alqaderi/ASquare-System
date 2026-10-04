using System.Collections.Immutable;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Organization.Domain;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Persistence;

/// <summary>
/// Builds <see cref="CurrentEmployeeAuthorizationContext"/> from trusted Organization rows: active employee, active
/// department membership, active role assignments, active committee memberships and effective committee
/// permissions (D-042). Returns null unless the employee is Active.
/// </summary>
internal static class EmployeeAuthorizationContextLoader
{
    public static async Task<CurrentEmployeeAuthorizationContext?> LoadActiveAsync(
        InternalSystemDbContext database,
        Guid employeeId,
        CancellationToken cancellationToken)
    {
        var status = await database.Employees
            .AsNoTracking()
            .Where(employee => employee.Id == employeeId && employee.EmploymentStatus == EmploymentStatus.Active)
            .Select(employee => (EmploymentStatus?)employee.EmploymentStatus)
            .SingleOrDefaultAsync(cancellationToken);

        if (status is null)
        {
            return null;
        }

        var activeDepartmentId = await database.EmployeeDepartmentMemberships
            .AsNoTracking()
            .Where(membership => membership.EmployeeId == employeeId && membership.EndedAt == null)
            .Select(membership => (Guid?)membership.DepartmentId)
            .SingleOrDefaultAsync(cancellationToken);

        var roleRows = await database.EmployeeRoleAssignments
            .AsNoTracking()
            .Where(assignment => assignment.EmployeeId == employeeId && assignment.EndedAt == null)
            .Join(
                database.Roles.AsNoTracking(),
                assignment => assignment.RoleId,
                role => role.Id,
                (assignment, role) => new
                {
                    RoleCode = role.Code,
                    assignment.ScopeDepartmentId,
                })
            .OrderBy(role => role.RoleCode)
            .ThenBy(role => role.ScopeDepartmentId)
            .ToListAsync(cancellationToken);
        var roles = roleRows
            .Select(role => new ActiveRoleGrant(role.RoleCode, role.ScopeDepartmentId))
            .ToImmutableArray();

        var groupRows = await database.OrganizationalGroupMemberships
            .AsNoTracking()
            .Where(membership => membership.EmployeeId == employeeId && membership.EndedAt == null)
            .Join(
                database.OrganizationalGroups.AsNoTracking().Where(group => group.IsActive),
                membership => membership.OrganizationalGroupId,
                group => group.Id,
                (membership, group) => new
                {
                    MembershipId = membership.Id,
                    GroupId = group.Id,
                    GroupCode = group.Code,
                })
            .OrderBy(group => group.GroupCode)
            .ThenBy(group => group.GroupId)
            .ToListAsync(cancellationToken);
        var groups = groupRows
            .Select(group => new ActiveOrganizationalGroup(group.GroupId, group.GroupCode))
            .ToImmutableArray();

        var permissions = ImmutableArray<string>.Empty;
        if (groupRows.Count > 0)
        {
            var groupIds = groupRows.Select(row => row.GroupId).ToArray();
            var membershipIds = groupRows.Select(row => row.MembershipId).ToArray();
            var committeeCodes = await database.OrganizationalGroupPermissionGrants
                .AsNoTracking()
                .Where(grant => groupIds.Contains(grant.OrganizationalGroupId) && grant.RevokedAt == null)
                .Select(grant => grant.PermissionCode)
                .ToListAsync(cancellationToken);
            var memberCodes = await database.OrganizationalGroupMembershipPermissionGrants
                .AsNoTracking()
                .Where(grant => membershipIds.Contains(grant.OrganizationalGroupMembershipId) && grant.RevokedAt == null)
                .Select(grant => grant.PermissionCode)
                .ToListAsync(cancellationToken);
            permissions = committeeCodes
                .Concat(memberCodes)
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal)
                .ToImmutableArray();
        }

        return new CurrentEmployeeAuthorizationContext(
            employeeId,
            status.Value.ToString(),
            activeDepartmentId,
            roles,
            groups)
        {
            Permissions = permissions,
        };
    }
}
