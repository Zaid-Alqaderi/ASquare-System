using A.Square.InternalSystem.Identity.Api.Requests;
using A.Square.InternalSystem.Identity.Application.Activation.CompleteActivation;
using A.Square.InternalSystem.Identity.Application.Activation.ValidateActivation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;

namespace A.Square.InternalSystem.Identity.Api.Controllers;

[ApiController]
[Authorize(Policy = IdentityApiPolicies.Worker)]
[Route("internal-api/v1/activation")]
public sealed class InternalActivationController(
    IValidateActivation validateActivation,
    ICompleteActivation completeActivation) : ControllerBase
{
    [HttpPost("validate")]
    public async Task<IActionResult> ValidateAsync(
        ValidateActivationRequest request, CancellationToken cancellationToken) =>
        this.FromValidateActivation(await validateActivation.ExecuteAsync(
            new ValidateActivationCommand(request.Token),
            cancellationToken));

    [HttpPost("complete")]
    public async Task<IActionResult> CompleteAsync(
        CompleteActivationRequest request,
        CancellationToken cancellationToken) =>
        this.FromCompleteActivation(await completeActivation.ExecuteAsync(
            new CompleteActivationCommand(request.ActivationProof, request.Password),
            cancellationToken));
}
