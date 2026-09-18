using System.Collections.Immutable;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Host.DevelopmentIdentity;

/// <summary>
/// Resolves Development-local identities by employee id without using <c>employee_identity_links</c>.
/// Roles, department membership, and organizational groups still come from persisted rows.
/// Non-Development identities delegate to the production resolver unchanged.
/// </summary>
internal sealed class DevelopmentCurrentEmployeeContextResolver(
    InternalSystemDbContext database,
    DatabaseCurrentEmployeeContextResolver inner) : ICurrentEmployeeContextResolver
{
    public Task<CurrentEmployeeAuthorizationContext?> ResolveAsync(
        ExternalRequestIdentity externalIdentity,
        CancellationToken cancellationToken = default)
    {
        if (externalIdentity.IsAuthenticated &&
            string.Equals(externalIdentity.Provider, DevelopmentIdentityConstants.Provider, StringComparison.Ordinal) &&
            Guid.TryParse(externalIdentity.SubjectId, out var employeeId))
        {
            return LoadActiveContextAsync(employeeId, cancellationToken);
        }

        return inner.ResolveAsync(externalIdentity, cancellationToken);
    }

    private async Task<CurrentEmployeeAuthorizationContext?> LoadActiveContextAsync(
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
            employeeId,
            status.Value.ToString(),
            activeDepartmentId,
            roles,
            groups);
    }
}
