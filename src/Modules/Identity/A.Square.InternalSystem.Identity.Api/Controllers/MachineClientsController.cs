using A.Square.InternalSystem.Identity.Api.Requests;
using A.Square.InternalSystem.Identity.Application.MachineClients.AuthenticateMachineClient;
using A.Square.InternalSystem.Identity.Application.MachineClients.RevokeCredential;
using A.Square.InternalSystem.Identity.Application.MachineClients.RotateCredential;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;

namespace A.Square.InternalSystem.Identity.Api.Controllers;

[ApiController]
[Authorize(Policy = IdentityApiPolicies.Worker)]
[Route("internal-api/v1/machine-clients")]
public sealed class MachineClientsController(
    IAuthenticateMachineClient authenticate,
    IRotateMachineClientCredential rotate,
    IRevokeMachineClientCredential revoke) : ControllerBase
{
    [HttpPost("authenticate")]
    public async Task<IActionResult> AuthenticateAsync(
        [FromHeader(Name = "X-Client-Id")] string? clientId,
        [FromHeader(Name = "X-Client-Secret")] string? clientSecret,
        CancellationToken cancellationToken) =>
        this.From(await authenticate.ExecuteAsync(
            new AuthenticateMachineClientCommand(clientId ?? string.Empty, clientSecret ?? string.Empty),
            cancellationToken));

    [HttpPost("credentials/rotate")]
    public async Task<IActionResult> RotateAsync(
        RotateMachineClientCredentialRequest request,
        CancellationToken cancellationToken) =>
        this.From(await rotate.ExecuteAsync(
            new RotateMachineClientCredentialCommand(request.ClientId),
            cancellationToken));

    [HttpPost("credentials/{credentialId:guid}/revoke")]
    public async Task<IActionResult> RevokeAsync(Guid credentialId, CancellationToken cancellationToken) =>
        this.From(await revoke.ExecuteAsync(new RevokeMachineClientCredentialCommand(credentialId), cancellationToken));
}
