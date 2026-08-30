using System.Text.RegularExpressions;

namespace A.Square.PublicApi.Modules.Submissions.Application;

public static partial class IdempotencyKeys
{
    /// <summary>
    /// Exact hyphenated UUID textual form (D). Hexadecimal letters are case-insensitive.
    /// </summary>
    [GeneratedRegex(
        "^[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-4[0-9a-fA-F]{3}-[89abAB][0-9a-fA-F]{3}-[0-9a-fA-F]{12}$",
        RegexOptions.CultureInvariant)]
    private static partial Regex HyphenatedUuidV4Pattern();

    public static Guid ParseUuidV4(string? value)
    {
        if (string.IsNullOrEmpty(value)
            || !HyphenatedUuidV4Pattern().IsMatch(value)
            || !Guid.TryParseExact(value, "D", out var key)
            || key == Guid.Empty
            || key.Version != 4)
        {
            throw SubmissionException.Validation("The idempotency key is invalid.");
        }

        return key;
    }
}
