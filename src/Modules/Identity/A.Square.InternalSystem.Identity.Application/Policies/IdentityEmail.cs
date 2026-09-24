using System.Text.RegularExpressions;

namespace A.Square.InternalSystem.Identity.Application;

public static class IdentityEmail
{
    public const string AllowedDomain = "a-square.org";
    public const string InvalidWorkEmailMessage = "Email must be a valid @a-square.org work address.";

    private static readonly Regex WorkEmailPattern = new(
        @"^[^@\s]+@a-square\.org$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public static string Normalize(string email) => email.Trim().ToUpperInvariant();

    public static bool IsWorkEmail(string? email) =>
        !string.IsNullOrWhiteSpace(email) && WorkEmailPattern.IsMatch(email.Trim());
}
