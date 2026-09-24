namespace A.Square.InternalSystem.Identity.Application;

public static class IdentityPasswordRules
{
    public const int MinimumLength = 12;
    public const string FailureMessage = "Password must be at least 12 characters.";

    public static bool IsValid(string? password) =>
        !string.IsNullOrWhiteSpace(password) && password.Length >= MinimumLength;
}
