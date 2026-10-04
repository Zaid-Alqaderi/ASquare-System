using A.Square.InternalSystem.Identity.Api.Requests;
using A.Square.InternalSystem.Identity.Application.Sessions.CreateSession;
using A.Square.InternalSystem.Identity.Application.Sessions.RefreshSession;
using A.Square.InternalSystem.Identity.Application.Sessions.RevokeAllSessions;
using A.Square.InternalSystem.Identity.Application.Sessions.RevokeSession;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;

namespace A.Square.InternalSystem.Identity.Api.Controllers;

[ApiController]
[Authorize(Policy = IdentityApiPolicies.NotExposed)]
[Route("api/v1/sessions")]
public sealed class SessionsController(
    ICreateSession createSession,
    IRefreshSession refreshSession,
    IRevokeSession revokeSession,
    IRevokeAllSessions revokeAllSessions) : ControllerBase
{
    [HttpPost("{employeeId:guid}")]
    public async Task<IActionResult> CreateAsync(Guid employeeId, CancellationToken cancellationToken) =>
        this.From(await createSession.ExecuteAsync(new CreateSessionCommand(employeeId), cancellationToken));

    [HttpPost("refresh")]
    public async Task<IActionResult> RefreshAsync(RefreshSessionRequest request, CancellationToken cancellationToken) =>
        this.From(await refreshSession.ExecuteAsync(new RefreshSessionCommand(request.RefreshToken), cancellationToken));

    [HttpPost("{sessionId:guid}/revoke")]
    public async Task<IActionResult> RevokeAsync(Guid sessionId, CancellationToken cancellationToken) =>
        this.From(await revokeSession.ExecuteAsync(new RevokeSessionCommand(sessionId), cancellationToken));

    [HttpPost("employees/{employeeId:guid}/revoke-all")]
    public async Task<IActionResult> RevokeAllAsync(Guid employeeId, CancellationToken cancellationToken) =>
        this.From(await revokeAllSessions.ExecuteAsync(new RevokeAllSessionsCommand(employeeId), cancellationToken));
}
