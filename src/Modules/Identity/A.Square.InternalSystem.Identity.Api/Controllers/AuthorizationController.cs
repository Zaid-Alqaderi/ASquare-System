using A.Square.InternalSystem.Identity.Api.Requests;
using A.Square.InternalSystem.Identity.Application.Authorization.AssignRole;
using A.Square.InternalSystem.Identity.Application.Authorization.GetPermissions;
using A.Square.InternalSystem.Identity.Application.Authorization.RemoveRole;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;

namespace A.Square.InternalSystem.Identity.Api.Controllers;

[ApiController]
[Authorize(Policy = IdentityApiPolicies.NotExposed)]
[Route("api/v1/authorization")]
public sealed class AuthorizationController(
    IAssignRole assignRole,
    IRemoveRole removeRole,
    IGetPermissions getPermissions) : ControllerBase
{
    [HttpPost("employees/{employeeId:guid}/roles")]
    public async Task<IActionResult> AssignAsync(
        Guid employeeId,
        AssignRoleRequest request,
        CancellationToken cancellationToken) =>
        this.From(await assignRole.ExecuteAsync(
            new AssignRoleCommand(employeeId, request.RoleId, request.AssignedByEmployeeId),
            cancellationToken));

    [HttpDelete("employees/{employeeId:guid}/roles/{roleId:guid}")]
    public async Task<IActionResult> RemoveAsync(Guid employeeId, Guid roleId, CancellationToken cancellationToken) =>
        this.From(await removeRole.ExecuteAsync(new RemoveRoleCommand(employeeId, roleId), cancellationToken));

    [HttpGet("employees/{employeeId:guid}/permissions")]
    public async Task<IActionResult> GetPermissionsAsync(Guid employeeId, CancellationToken cancellationToken) =>
        this.From(await getPermissions.ExecuteAsync(employeeId, cancellationToken));
}
