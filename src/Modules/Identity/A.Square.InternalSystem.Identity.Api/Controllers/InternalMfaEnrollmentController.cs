using A.Square.InternalSystem.Identity.Api.Requests;
using A.Square.InternalSystem.Identity.Application.Mfa.Enrollment;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;

namespace A.Square.InternalSystem.Identity.Api.Controllers;

[ApiController]
[Authorize(Policy = IdentityApiPolicies.Worker)]
[Route("internal-api/v1/mfa/enrollment")]
public sealed class InternalMfaEnrollmentController(
    IValidateMfaEnrollmentToken validateEnrollment,
    ISetupMfaEnrollment setupEnrollment,
    ICompleteMfaEnrollment completeEnrollment) : ControllerBase
{
    [HttpPost("validate")]
    public async Task<IActionResult> ValidateAsync(
        ValidateMfaEnrollmentRequest request,
        CancellationToken cancellationToken) =>
        this.FromValidateMfaEnrollment(await validateEnrollment.ExecuteAsync(
            new ValidateMfaEnrollmentTokenCommand(request.Token),
            cancellationToken));

    [HttpPost("setup")]
    public async Task<IActionResult> SetupAsync(
        SetupMfaEnrollmentRequest request,
        CancellationToken cancellationToken) =>
        this.FromSetupMfaEnrollment(await setupEnrollment.ExecuteAsync(
            new SetupMfaEnrollmentCommand(request.EnrollmentProof),
            cancellationToken));

    [HttpPost("complete")]
    public async Task<IActionResult> CompleteAsync(
        CompleteMfaEnrollmentRequest request,
        CancellationToken cancellationToken) =>
        this.FromCompleteMfaEnrollment(await completeEnrollment.ExecuteAsync(
            new CompleteMfaEnrollmentCommand(request.EnrollmentProof, request.Code),
            cancellationToken));
}
