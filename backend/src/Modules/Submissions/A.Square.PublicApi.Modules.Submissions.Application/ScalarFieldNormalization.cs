using System.Globalization;
using System.Net.Mail;
using System.Text;
using System.Text.RegularExpressions;

namespace A.Square.PublicApi.Modules.Submissions.Application;

/// <summary>
/// Shared scalar-field normalization helpers aligned with SUBMISSION_REQUIREMENTS §3.
/// </summary>
public static class ScalarFieldNormalization
{
    private static readonly Regex CanonicalSlug = new(
        "^[a-z0-9]+(-[a-z0-9]+)*$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public static string? TrimToNull(string? value)
    {
        if (value is null)
        {
            return null;
        }

        var trimmed = value.Trim();
        return trimmed.Length == 0 ? null : NormalizeUnicode(trimmed);
    }

    public static string TrimRequired(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        var trimmed = NormalizeUnicode(value.Trim());
        if (trimmed.Length == 0)
        {
            throw SubmissionException.Validation("A required field is missing.");
        }

        return trimmed;
    }

    public static string NormalizeMultiline(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        return NormalizeUnicode(
            value
                .Replace("\r\n", "\n", StringComparison.Ordinal)
                .Replace('\r', '\n')
                .Trim());
    }

    public static string? NormalizeOptionalMultiline(string? value)
    {
        if (value is null)
        {
            return null;
        }

        var normalized = NormalizeMultiline(value);
        return normalized.Length == 0 ? null : normalized;
    }

    public static string NormalizeUnicode(string value)
    {
        return value.Normalize(NormalizationForm.FormC);
    }

    public static string RequireLength(string value, int minInclusive, int maxInclusive, string field)
    {
        if (value.Length < minInclusive || value.Length > maxInclusive)
        {
            throw SubmissionException.Validation($"The {field} length is invalid.");
        }

        return value;
    }

    public static string? OptionalMaxLength(string? value, int maxInclusive, string field)
    {
        if (value is null)
        {
            return null;
        }

        if (value.Length > maxInclusive)
        {
            throw SubmissionException.Validation($"The {field} length is invalid.");
        }

        return value;
    }

    public static void RejectMarkup(string? value)
    {
        if (value is null)
        {
            return;
        }

        if (value.Contains('<', StringComparison.Ordinal) || value.Contains('>', StringComparison.Ordinal))
        {
            throw SubmissionException.Validation("Markup is not allowed.");
        }
    }

    public static void RejectControlCharacters(string? value, bool allowNewlines)
    {
        if (value is null)
        {
            return;
        }

        foreach (var character in value)
        {
            if (character is '\n' && allowNewlines)
            {
                continue;
            }

            if (char.IsControl(character))
            {
                throw SubmissionException.Validation("Control characters are not allowed.");
            }
        }
    }

    public static string NormalizeEmail(string value)
    {
        var trimmed = TrimRequired(value);
        RejectMarkup(trimmed);
        RejectControlCharacters(trimmed, allowNewlines: false);

        if (trimmed.Length > 254)
        {
            throw SubmissionException.Validation("The email length is invalid.");
        }

        MailAddress parsed;
        try
        {
            parsed = new MailAddress(trimmed);
        }
        catch (FormatException)
        {
            throw SubmissionException.Validation("The email is invalid.");
        }

        var normalized = parsed.Address.ToLowerInvariant();
        if (normalized.Length > 254 || normalized.Contains(' ', StringComparison.Ordinal))
        {
            throw SubmissionException.Validation("The email is invalid.");
        }

        return normalized;
    }

    public static string NormalizeRequiredSlug(string value, string field)
    {
        var trimmed = TrimRequired(value);
        RejectMarkup(trimmed);
        RejectControlCharacters(trimmed, allowNewlines: false);
        if (!CanonicalSlug.IsMatch(trimmed))
        {
            throw SubmissionException.Validation($"The {field} is invalid.");
        }

        return trimmed;
    }

    public static string? NormalizeOptionalSlug(string? value, string field)
    {
        var trimmed = TrimToNull(value);
        if (trimmed is null)
        {
            return null;
        }

        return NormalizeRequiredSlug(trimmed, field);
    }

    public static bool ParseRequiredTrue(string? value)
    {
        var trimmed = TrimToNull(value);
        if (!string.Equals(trimmed, "true", StringComparison.Ordinal))
        {
            throw SubmissionException.Validation("Consent is required.");
        }

        return true;
    }

    public static string CanonicalNull(string? value) => value ?? string.Empty;

    public static string InvariantInt64(long value) =>
        value.ToString(CultureInfo.InvariantCulture);
}
