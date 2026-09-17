using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Authorization;
using A.Square.InternalSystem.Organization.Domain;

namespace A.Square.InternalSystem.Host;

internal sealed class MainCurrentActorAccessor(
    IHttpContextAccessor httpContextAccessor,
    IExternalRequestIdentityAccessor identityAccessor,
    ICurrentEmployeeContextResolver employeeResolver) : ICurrentActorAccessor
{
    public async ValueTask<InternalActor?> GetCurrentAsync(CancellationToken cancellationToken = default)
    {
        var identity = await identityAccessor.ReadAsync(cancellationToken);
        var context = await employeeResolver.ResolveAsync(identity, cancellationToken);
        if (context is null || !Guid.TryParse(identity.TenantId, out var tenantId) ||
            !Guid.TryParse(identity.SubjectId, out var objectId))
        {
            return null;
        }

        var role = context.Roles
            .Select(grant => (Role: ParseRole(grant.RoleCode), grant.ScopeDepartmentId))
            .OrderByDescending(item => item.Role)
            .FirstOrDefault(item => item.Role is not null).Role;
        if (role is null)
        {
            return null;
        }

        var departments = context.Roles
            .Where(grant => grant.ScopeDepartmentId.HasValue)
            .Select(grant => grant.ScopeDepartmentId!.Value)
            .Concat(context.ActiveDepartmentId is { } departmentId ? [departmentId] : [])
            .ToHashSet();
        // The ratified foundation contains only the business roles and the
        // separately-owned committee membership. It does not contain workflow
        // reviewer assignments, so never manufacture a reviewer scope from a
        // department role and forward it to a Website adapter.
        var scopes = Array.Empty<WorkflowCapabilityScope>();
        // Organizational group codes are normalized storage values. Use the
        // ratified stable identifier rather than a display/code spelling so
        // committee membership survives harmless code formatting changes.
        var committee = context.OrganizationalGroups.Any(group =>
            group.GroupId == FoundationReferenceData.OrganizationalGroups.AdministrationCommitteeId);

        return InternalActor.TryCreate(
            context.EmployeeId,
            tenantId,
            objectId,
            httpContextAccessor.HttpContext?.User.Identity?.Name,
            role.Value,
            departments,
            scopes,
            out var actor,
            committee)
            ? actor
            : null;
    }

    private static BusinessRole? ParseRole(string code) => code switch
    {
        "CEO" => BusinessRole.ChiefExecutiveOfficer,
        "HeadOfDepartment" => BusinessRole.Head,
        "Administration" => BusinessRole.GlobalAdministrator,
        "Employee" => BusinessRole.Employee,
        _ => null,
    };
}
