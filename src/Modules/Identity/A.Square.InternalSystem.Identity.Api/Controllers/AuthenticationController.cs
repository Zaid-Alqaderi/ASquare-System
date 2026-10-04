using A.Square.InternalSystem.Identity.Api.Requests;
using A.Square.InternalSystem.Identity.Application.Authentication.VerifyCredentials;
using A.Square.InternalSystem.Identity.Application.Passwords.RequestPasswordReset;
using A.Square.InternalSystem.Identity.Application.Passwords.ResetPassword;
using A.Square.InternalSystem.Identity.Application.Passwords.ValidatePasswordReset;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;

namespace A.Square.InternalSystem.Identity.Api.Controllers;

[ApiController]
[Authorize(Policy = IdentityApiPolicies.Worker)]
[Route("internal-api/v1/auth")]
public sealed class AuthenticationController(
    IVerifyCredentials verifyCredentials,
    IRequestPasswordReset requestPasswordReset,
    IValidatePasswordReset validatePasswordReset,
    IResetPassword resetPassword) : ControllerBase
{
    [HttpPost("verify-credentials")]
    public async Task<IActionResult> VerifyCredentialsAsync(VerifyCredentialsRequest request, CancellationToken cancellationToken) =>
        this.FromVerifyCredentials(await verifyCredentials.ExecuteAsync(
            new VerifyCredentialsCommand(request.Email, request.Password),
            cancellationToken));

    [HttpPost("forgot-password")]
    public async Task<IActionResult> ForgotPasswordAsync(RequestPasswordResetRequest request, CancellationToken cancellationToken) =>
        this.From(await requestPasswordReset.ExecuteAsync(
            new RequestPasswordResetCommand(request.Email),
            cancellationToken));

    [HttpPost("reset-password/validate")]
    public async Task<IActionResult> ValidatePasswordResetAsync(
        ValidatePasswordResetRequest request,
        CancellationToken cancellationToken) =>
        this.FromValidatePasswordReset(await validatePasswordReset.ExecuteAsync(
            new ValidatePasswordResetCommand(request.Token),
            cancellationToken));

    [HttpPost("reset-password/complete")]
    public async Task<IActionResult> ResetPasswordAsync(ResetPasswordRequest request, CancellationToken cancellationToken) =>
        this.From(await resetPassword.ExecuteAsync(
            new ResetPasswordCommand(request.PasswordResetProof, request.NewPassword),
            cancellationToken));
}
