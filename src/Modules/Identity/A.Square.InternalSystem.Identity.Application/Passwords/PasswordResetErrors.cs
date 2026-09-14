namespace A.Square.InternalSystem.Identity.Application.Passwords;

internal static class PasswordResetErrors
{
    public const string PublicMessage = "This password reset link is invalid or has expired.";

    public static IdentityResult Invalid() =>
        IdentityResult.Failure(IdentityErrorCodes.InvalidPasswordReset, PublicMessage);

    public static IdentityResult<T> Invalid<T>() =>
        IdentityResult<T>.Failure(IdentityErrorCodes.InvalidPasswordReset, PublicMessage);
}
