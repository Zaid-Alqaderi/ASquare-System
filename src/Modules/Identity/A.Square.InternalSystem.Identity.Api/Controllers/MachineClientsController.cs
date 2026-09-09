using A.Square.InternalSystem.Identity.Application.MachineClients.AuthenticateMachineClient;
using A.Square.InternalSystem.Identity.Application.MachineClients.RevokeCredential;
using A.Square.InternalSystem.Identity.Application.MachineClients.RotateCredential;
using A.Square.InternalSystem.Identity.Api.Requests;
using Microsoft.AspNetCore.Mvc;

namespace A.Square.InternalSystem.Identity.Api.Controllers;

[ApiController]
[Route("api/v1/machine-clients")]
public sealed class MachineClientsController(
    IAuthenticateMachineClient authenticate,
    IRotateMachineClientCredential rotate,
    IRevokeMachineClientCredential revoke) : ControllerBase
{
    [HttpPost("authenticate")]
    public async Task<IActionResult> AuthenticateAsync(
        AuthenticateMachineClientRequest request,
        CancellationToken cancellationToken) =>
        this.From(await authenticate.ExecuteAsync(
            new AuthenticateMachineClientCommand(request.ClientId, request.Secret),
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
