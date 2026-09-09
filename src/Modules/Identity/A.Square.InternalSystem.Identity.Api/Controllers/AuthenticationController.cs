using A.Square.InternalSystem.Identity.Application.Authentication.Login;
using A.Square.InternalSystem.Identity.Application.Authentication.Logout;
using A.Square.InternalSystem.Identity.Application.Authentication.VerifyCredentials;
using A.Square.InternalSystem.Identity.Api.Requests;
using Microsoft.AspNetCore.Mvc;

namespace A.Square.InternalSystem.Identity.Api.Controllers;

[ApiController]
[Route("api/v1/authentication")]
public sealed class AuthenticationController(
    IVerifyCredentials verifyCredentials,
    ILogin login,
    ILogout logout) : ControllerBase
{
    [HttpPost("verify")]
    public async Task<IActionResult> VerifyAsync(VerifyCredentialsRequest request, CancellationToken cancellationToken) =>
        this.From(await verifyCredentials.ExecuteAsync(
            new VerifyCredentialsCommand(request.Email, request.Password),
            cancellationToken));

    [HttpPost("login")]
    public async Task<IActionResult> LoginAsync(LoginRequest request, CancellationToken cancellationToken) =>
        this.From(await login.ExecuteAsync(new LoginCommand(request.Email, request.Password), cancellationToken));

    [HttpPost("logout/{sessionId:guid}")]
    public async Task<IActionResult> LogoutAsync(Guid sessionId, CancellationToken cancellationToken) =>
        this.From(await logout.ExecuteAsync(new LogoutCommand(sessionId), cancellationToken));
}
