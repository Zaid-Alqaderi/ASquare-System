using System.Text.RegularExpressions;

namespace A.Square.InternalSystem.Identity.Application;

public static class IdentityPersonName
{
    public const int MaxLength = 100;
    public const string FailureMessage =
        "First and last name must be 1–100 characters and contain only letters, spaces, hyphens, or apostrophes.";

    private static readonly Regex NamePattern = new(
        @"^[\p{L}\p{M}]+(?:[ '\-][\p{L}\p{M}]+)*$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static bool IsValid(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var trimmed = value.Trim();
        return trimmed.Length is >= 1 and <= MaxLength && NamePattern.IsMatch(trimmed);
    }
}
