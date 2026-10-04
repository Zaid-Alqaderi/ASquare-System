using A.Square.InternalSystem.Identity.Api.Requests;
using A.Square.InternalSystem.Identity.Application.Mfa.Challenge;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;

namespace A.Square.InternalSystem.Identity.Api.Controllers;

[ApiController]
[Authorize(Policy = IdentityApiPolicies.Worker)]
[Route("internal-api/v1/mfa/challenges")]
public sealed class InternalMfaChallengeController(ICompleteMfaChallenge completeChallenge) : ControllerBase
{
    [HttpPost("complete")]
    public async Task<IActionResult> CompleteAsync(
        CompleteMfaChallengeRequest request,
        CancellationToken cancellationToken) =>
        this.FromCompleteMfaChallenge(await completeChallenge.ExecuteAsync(
            new CompleteMfaChallengeCommand(request.MfaPendingProof, request.Code),
            cancellationToken));
}
