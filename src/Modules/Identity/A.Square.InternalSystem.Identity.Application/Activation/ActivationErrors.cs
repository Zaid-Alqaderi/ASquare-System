namespace A.Square.InternalSystem.Identity.Application.Activation;

internal static class ActivationErrors
{
    public const string PublicMessage = "This activation link is invalid or has expired.";

    public static IdentityResult Invalid() =>
        IdentityResult.Failure(IdentityErrorCodes.InvalidActivation, PublicMessage);

    public static IdentityResult<T> Invalid<T>() =>
        IdentityResult<T>.Failure(IdentityErrorCodes.InvalidActivation, PublicMessage);
}
