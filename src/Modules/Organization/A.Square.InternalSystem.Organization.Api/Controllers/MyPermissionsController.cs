using A.Square.InternalSystem.Application.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace A.Square.InternalSystem.Organization.Api.Controllers;

/// <summary>
/// D-042: the caller's effective committee permission codes, for UI gating only. Every module still enforces its own
/// rule server-side.
/// </summary>
[ApiController]
[Authorize(Policy = InternalAuthorizationPolicies.AuthenticatedInternalUser)]
[Route("api/v1/organization/me/permissions")]
public sealed class MyPermissionsController(
    IExternalRequestIdentityAccessor identityAccessor,
    ICurrentEmployeeContextResolver employeeResolver) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(MyPermissionsResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<MyPermissionsResponse>> GetAsync(CancellationToken cancellationToken = default)
    {
        var identity = await identityAccessor.ReadAsync(cancellationToken);
        var employee = await employeeResolver.ResolveAsync(identity, cancellationToken);
        if (employee is null)
        {
            return Unauthorized();
        }

        return Ok(new MyPermissionsResponse(
            employee.EmployeeId,
            employee.Permissions.IsDefault ? [] : employee.Permissions.ToArray(),
            employee.Roles.Select(role => role.RoleCode).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray(),
            employee.ActiveDepartmentId,
            employee.Roles
                .OrderBy(role => role.RoleCode, StringComparer.Ordinal)
                .ThenBy(role => role.ScopeDepartmentId)
                .Select(role => new MyActiveRoleResponse(role.RoleCode, role.ScopeDepartmentId))
                .ToArray(),
            employee.OrganizationalGroups
                .Select(group => group.GroupCode)
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal)
                .ToArray()));
    }
}

public sealed record MyPermissionsResponse(
    Guid EmployeeId,
    IReadOnlyList<string> Permissions,
    IReadOnlyList<string> RoleCodes,
    Guid? ActiveDepartmentId,
    IReadOnlyList<MyActiveRoleResponse> Roles,
    IReadOnlyList<string> OrganizationalGroupCodes);

public sealed record MyActiveRoleResponse(string RoleCode, Guid? ScopeDepartmentId);
