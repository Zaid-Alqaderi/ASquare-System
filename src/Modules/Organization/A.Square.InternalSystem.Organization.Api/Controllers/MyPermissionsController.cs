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
            employee.Permissions.IsDefault ? [] : employee.Permissions.ToArray(),
            employee.Roles.Select(role => role.RoleCode).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray()));
    }
}

public sealed record MyPermissionsResponse(IReadOnlyList<string> Permissions, IReadOnlyList<string> RoleCodes);
