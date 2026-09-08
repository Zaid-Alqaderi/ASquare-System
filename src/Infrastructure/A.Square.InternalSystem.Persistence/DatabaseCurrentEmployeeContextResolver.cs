using System.Collections.Immutable;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Organization.Domain;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Persistence;

public sealed class DatabaseCurrentEmployeeContextResolver(InternalSystemDbContext database)
    : ICurrentEmployeeContextResolver
{
    public async Task<CurrentEmployeeAuthorizationContext?> ResolveAsync(
        ExternalRequestIdentity externalIdentity,
        CancellationToken cancellationToken = default)
    {
        if (!externalIdentity.IsAuthenticated ||
            string.IsNullOrWhiteSpace(externalIdentity.Provider) ||
            string.IsNullOrWhiteSpace(externalIdentity.SubjectId))
        {
            return null;
        }

        var employeeId = await database.EmployeeIdentityLinks
            .AsNoTracking()
            .Where(link =>
                link.UnlinkedAt == null &&
                link.IdentityProvider == externalIdentity.Provider &&
                link.TenantId == externalIdentity.TenantId &&
                link.SubjectId == externalIdentity.SubjectId)
            .Select(link => (Guid?)link.EmployeeId)
            .SingleOrDefaultAsync(cancellationToken);

        if (employeeId is null)
        {
            return null;
        }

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
                (_, group) => new
                {
                    GroupId = group.Id,
                    GroupCode = group.Code,
                })
            .OrderBy(group => group.GroupCode)
            .ThenBy(group => group.GroupId)
            .ToListAsync(cancellationToken);
        var groups = groupRows
            .Select(group => new ActiveOrganizationalGroup(group.GroupId, group.GroupCode))
            .ToImmutableArray();

        return new CurrentEmployeeAuthorizationContext(
            employeeId.Value,
            status.Value.ToString(),
            activeDepartmentId,
            roles,
            groups);
    }
}
