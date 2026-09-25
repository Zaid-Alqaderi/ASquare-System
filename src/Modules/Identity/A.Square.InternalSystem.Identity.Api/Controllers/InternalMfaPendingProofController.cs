using A.Square.InternalSystem.Identity.Api.Requests;
using A.Square.InternalSystem.Identity.Application.Mfa.Challenge;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace A.Square.InternalSystem.Identity.Api.Controllers;

[ApiController]
[Authorize(Policy = IdentityApiPolicies.Worker)]
[Route("internal-api/v1/mfa/pending-proofs")]
public sealed class InternalMfaPendingProofController(IValidateMfaPendingProof validatePendingProof) : ControllerBase
{
    [HttpPost("validate")]
    public async Task<IActionResult> ValidateAsync(
        ValidateMfaPendingProofRequest request,
        CancellationToken cancellationToken) =>
        this.FromValidateMfaPendingProof(await validatePendingProof.ExecuteAsync(
            new ValidateMfaPendingProofCommand(request.MfaPendingProof),
            cancellationToken));
}
