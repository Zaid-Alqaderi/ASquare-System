using A.Square.InternalSystem.Identity.Api.Requests;
using A.Square.InternalSystem.Identity.Application;
using A.Square.InternalSystem.Identity.Application.Activation.CompleteActivation;
using A.Square.InternalSystem.Identity.Application.Activation.ValidateActivation;
using A.Square.InternalSystem.Identity.Application.Authentication.VerifyCredentials;
using A.Square.InternalSystem.Identity.Application.Employees.GetCurrentEmployee;
using A.Square.InternalSystem.Identity.Application.Mfa.Challenge;
using A.Square.InternalSystem.Identity.Application.Mfa.Enrollment;
using A.Square.InternalSystem.Identity.Application.Passwords.ValidatePasswordReset;
using A.Square.InternalSystem.Identity.Application.Workers.RotateWorkerSecret;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace A.Square.InternalSystem.Identity.Api.Controllers;

internal static class IdentityHttp
{
    public static ActionResult From(this ControllerBase controller, IdentityResult result)
    {
        if (result.Succeeded)
        {
            return controller.NoContent();
        }

        return controller.ProblemFrom(result.Error!);
    }

    public static ActionResult From<T>(this ControllerBase controller, IdentityResult<T> result)
    {
        if (result.Succeeded)
        {
            return controller.Ok(result.Value);
        }

        return controller.ProblemFrom(result.Error!);
    }

    public static ActionResult FromVerifyCredentials(
        this ControllerBase controller,
        IdentityResult<VerifyCredentialsResult> result)
    {
        if (result.Succeeded)
        {
            return controller.Ok(new VerifyCredentialsResponse(result.Value!.MfaPendingProof));
        }

        return controller.ProblemFrom(result.Error!);
    }

    public static ActionResult FromValidateMfaPendingProof(
        this ControllerBase controller,
        IdentityResult<ValidateMfaPendingProofResult> result)
    {
        if (result.Succeeded)
        {
            return controller.Ok(new ValidateMfaPendingProofResponse(result.Value!.ExpiresAt.ToUnixTimeSeconds()));
        }

        return controller.ProblemFrom(result.Error!);
    }

    public static ActionResult FromValidateActivation(
        this ControllerBase controller,
        IdentityResult<ValidateActivationResult> result)
    {
        if (result.Succeeded)
        {
            return controller.Ok(new ValidateActivationResponse(
                "ACTIVATION_VALID",
                result.Value!.Email,
                result.Value.ActivationProof));
        }

        return controller.ProblemFrom(result.Error!);
    }

    public static ActionResult FromCompleteActivation(
        this ControllerBase controller,
        IdentityResult<CompleteActivationResult> result)
    {
        if (result.Succeeded)
        {
            return controller.Ok(new CompleteActivationResponse(
                "MFA_ENROLLMENT_REQUIRED",
                result.Value!.MfaEnrollmentToken));
        }

        return controller.ProblemFrom(result.Error!);
    }

    public static ActionResult FromValidatePasswordReset(
        this ControllerBase controller,
        IdentityResult<ValidatePasswordResetResult> result)
    {
        if (result.Succeeded)
        {
            return controller.Ok(new ValidatePasswordResetResponse(
                "PASSWORD_RESET_VALID",
                result.Value!.PasswordResetProof));
        }

        return controller.ProblemFrom(result.Error!);
    }

    public static ActionResult FromValidateMfaEnrollment(
        this ControllerBase controller,
        IdentityResult<ValidateMfaEnrollmentTokenResult> result)
    {
        if (result.Succeeded)
        {
            return controller.Ok(new ValidateMfaEnrollmentResponse(
                "ENROLLMENT_VALID",
                result.Value!.EnrollmentProof));
        }

        return controller.ProblemFrom(result.Error!);
    }

    public static ActionResult FromSetupMfaEnrollment(
        this ControllerBase controller,
        IdentityResult<SetupMfaEnrollmentResult> result)
    {
        if (result.Succeeded)
        {
            return controller.Ok(new SetupMfaEnrollmentResponse(
                "READY",
                result.Value!.EnrollmentId,
                result.Value.SharedSecret,
                result.Value.ChallengeId,
                result.Value.OtpauthUrl));
        }

        return controller.ProblemFrom(result.Error!);
    }

    public static ActionResult FromCompleteMfaEnrollment(
        this ControllerBase controller,
        IdentityResult<CompleteMfaEnrollmentResult> result)
    {
        if (result.Succeeded)
        {
            return controller.Ok(new CompleteMfaEnrollmentResponse(
                "CONFIRMED",
                result.Value!.RecoveryCodes));
        }

        return controller.ProblemFrom(result.Error!);
    }

    public static ActionResult FromCompleteMfaChallenge(
        this ControllerBase controller,
        IdentityResult<CompleteMfaChallengeResult> result)
    {
        if (result.Succeeded)
        {
            return controller.Ok(new CompleteMfaChallengeResponse(
                result.Value!.SessionId,
                result.Value.RefreshToken,
                result.Value.AccessToken));
        }

        return controller.ProblemFrom(result.Error!);
    }

    public static ActionResult FromCurrentEmployee(
        this ControllerBase controller,
        IdentityResult<CurrentEmployeeDetails> result)
    {
        if (result.Succeeded)
        {
            return controller.Ok(new CurrentEmployeeResponse(
                result.Value!.EmployeeId,
                result.Value.Email,
                result.Value.FirstName,
                result.Value.LastName,
                result.Value.Status));
        }

        return controller.ProblemFrom(result.Error!);
    }

    public static ActionResult FromRotateWorkerSecret(
        this ControllerBase controller,
        IdentityResult<RotateWorkerSecretResult> result)
    {
        if (result.Succeeded)
        {
            return controller.Ok(new RotateWorkerSecretResponse(result.Value!.Secret));
        }

        return controller.ProblemFrom(result.Error!);
    }

    public static ActionResult CreatedFrom<T>(this ControllerBase controller, IdentityResult<T> result, string location)
    {
        if (result.Succeeded)
        {
            return controller.Created(location, result.Value);
        }

        return controller.ProblemFrom(result.Error!);
    }

    private static ActionResult ProblemFrom(this ControllerBase controller, IdentityError error)
    {
        var status = error.Code switch
        {
            IdentityErrorCodes.NotFound => StatusCodes.Status404NotFound,
            IdentityErrorCodes.Conflict => StatusCodes.Status409Conflict,
            IdentityErrorCodes.InvalidCredentials or IdentityErrorCodes.Unauthorized or IdentityErrorCodes.MfaFailed =>
                StatusCodes.Status401Unauthorized,
            IdentityErrorCodes.Locked or IdentityErrorCodes.Suspended or IdentityErrorCodes.Disabled
                or IdentityErrorCodes.Offboarded or IdentityErrorCodes.Pending or IdentityErrorCodes.Revoked
                or IdentityErrorCodes.Forbidden =>
                StatusCodes.Status403Forbidden,
            IdentityErrorCodes.MfaRequired => StatusCodes.Status401Unauthorized,
            IdentityErrorCodes.Expired => StatusCodes.Status410Gone,
            IdentityErrorCodes.InvalidActivation or IdentityErrorCodes.InvalidEnrollment
                or IdentityErrorCodes.InvalidPasswordReset => StatusCodes.Status400BadRequest,
            _ => StatusCodes.Status400BadRequest,
        };

        return controller.Problem(detail: error.Message, statusCode: status, title: error.Code);
    }
}
