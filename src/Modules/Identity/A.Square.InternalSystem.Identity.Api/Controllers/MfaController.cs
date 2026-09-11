using A.Square.InternalSystem.Identity.Api.Requests;
using A.Square.InternalSystem.Identity.Application.Mfa.Challenge;
using A.Square.InternalSystem.Identity.Application.Mfa.DisableMfa;
using A.Square.InternalSystem.Identity.Application.Mfa.RegenerateRecoveryCodes;
using Microsoft.AspNetCore.Mvc;

namespace A.Square.InternalSystem.Identity.Api.Controllers;

[ApiController]
[Route("api/v1/mfa")]
public sealed class MfaController(
    ICompleteMfaChallenge completeChallenge,
    IDisableMfa disableMfa,
    IRegenerateRecoveryCodes regenerateRecoveryCodes) : ControllerBase
{
    [HttpPost("challenges/complete")]
    public async Task<IActionResult> CompleteChallengeAsync(ConfirmMfaRequest request, CancellationToken cancellationToken) =>
        this.From(await completeChallenge.ExecuteAsync(
            new CompleteMfaChallengeCommand(request.ChallengeId, request.Code),
            cancellationToken));

    [HttpPost("{employeeId:guid}/disable")]
    public async Task<IActionResult> DisableAsync(
        Guid employeeId,
        DisableMfaRequest request,
        CancellationToken cancellationToken) =>
        this.From(await disableMfa.ExecuteAsync(new DisableMfaCommand(employeeId, request.Password), cancellationToken));

    [HttpPost("{employeeId:guid}/recovery-codes")]
    public async Task<IActionResult> RegenerateAsync(Guid employeeId, CancellationToken cancellationToken) =>
        this.From(await regenerateRecoveryCodes.ExecuteAsync(
            new RegenerateRecoveryCodesCommand(employeeId),
            cancellationToken));
}
