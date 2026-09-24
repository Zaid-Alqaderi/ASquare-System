using A.Square.InternalSystem.Identity.Api.Requests;
using A.Square.InternalSystem.Identity.Application.Passwords.ChangePassword;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;

namespace A.Square.InternalSystem.Identity.Api.Controllers;

[ApiController]
[Authorize(Policy = IdentityApiPolicies.NotExposed)]
[Route("api/v1/passwords")]
public sealed class PasswordsController(IChangePassword changePassword) : ControllerBase
{
    [HttpPost("{employeeId:guid}/change")]
    public async Task<IActionResult> ChangeAsync(
        Guid employeeId,
        ChangePasswordRequest request,
        CancellationToken cancellationToken) =>
        this.From(await changePassword.ExecuteAsync(
            new ChangePasswordCommand(employeeId, request.CurrentPassword, request.NewPassword),
            cancellationToken));
}
