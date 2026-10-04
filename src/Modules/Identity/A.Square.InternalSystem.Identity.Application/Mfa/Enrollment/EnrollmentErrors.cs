namespace A.Square.InternalSystem.Identity.Application.Mfa.Enrollment;

internal static class EnrollmentErrors
{
    public const string PublicMessage = "This MFA enrollment link is invalid or has expired.";

    public static IdentityResult Invalid() =>
        IdentityResult.Failure(IdentityErrorCodes.InvalidEnrollment, PublicMessage);

    public static IdentityResult<T> Invalid<T>() =>
        IdentityResult<T>.Failure(IdentityErrorCodes.InvalidEnrollment, PublicMessage);
}
