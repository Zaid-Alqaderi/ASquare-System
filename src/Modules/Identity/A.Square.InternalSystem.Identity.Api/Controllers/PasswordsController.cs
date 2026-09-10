using A.Square.InternalSystem.Identity.Api.Requests;
using A.Square.InternalSystem.Identity.Application.Passwords.ChangePassword;
using A.Square.InternalSystem.Identity.Application.Passwords.SetInitialPassword;
using Microsoft.AspNetCore.Mvc;

namespace A.Square.InternalSystem.Identity.Api.Controllers;

[ApiController]
[Route("api/v1/passwords")]
public sealed class PasswordsController(
    ISetInitialPassword setInitialPassword,
    IChangePassword changePassword) : ControllerBase
{
    [HttpPost("{employeeId:guid}/initial")]
    public async Task<IActionResult> SetInitialAsync(
        Guid employeeId,
        SetInitialPasswordRequest request,
        CancellationToken cancellationToken) =>
        this.From(await setInitialPassword.ExecuteAsync(
            new SetInitialPasswordCommand(employeeId, request.Password),
            cancellationToken));

    [HttpPost("{employeeId:guid}/change")]
    public async Task<IActionResult> ChangeAsync(
        Guid employeeId,
        ChangePasswordRequest request,
        CancellationToken cancellationToken) =>
        this.From(await changePassword.ExecuteAsync(
            new ChangePasswordCommand(employeeId, request.CurrentPassword, request.NewPassword),
            cancellationToken));
}
