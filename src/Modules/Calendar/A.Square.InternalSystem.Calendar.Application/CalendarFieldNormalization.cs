using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace A.Square.InternalSystem.Calendar.Application;

public static partial class CalendarFieldNormalization
{
    public const int TitleMaxScalars = 200;
    public const int DescriptionMaxScalars = 4000;
    public const int ClientNameMaxScalars = 200;
    public const int LocationTextMaxScalars = 500;
    public const int OnlineMeetingUrlMaxScalars = 2000;
    public const int ExternalDisplayNameMaxScalars = 200;
    public const int ExternalOrganizationMaxScalars = 200;
    public const int ExternalEmailMaxScalars = 320;
    public const int ExternalEmailLocalMaxScalars = 64;
    public const int TimeZoneIdMaxScalars = 64;
    public const int SearchMaxScalars = 100;
    public const int MaxActiveInternalParticipants = 200;
    public const int MaxCreateOtherInternalParticipants = 199;
    public const int MaxActiveExternalParticipants = 100;

    private static readonly char[] CanonicalEdgeTrimChars = [' ', '\t', '\n', '\r'];

    [GeneratedRegex(
        @"^[a-z0-9!#$%&'*+/=?^_`{|}~-]+(?:\.[a-z0-9!#$%&'*+/=?^_`{|}~-]+)*$",
        RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex ExternalEmailLocalRegex();

    [GeneratedRegex(
        @"^[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?(?:\.[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?)+$",
        RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex ExternalEmailDomainRegex();

    public static string TrimCanonicalEdges(string value) =>
        value.Trim(CanonicalEdgeTrimChars);

    public static string? CanonicalTrimToNull(string? value)
    {
        if (value is null)
        {
            return null;
        }

        var trimmed = TrimCanonicalEdges(value);
        return trimmed.Length == 0 ? null : trimmed;
    }

    public static int UnicodeScalarCount(string value)
    {
        var count = 0;
        foreach (var _ in value.EnumerateRunes())
        {
            count++;
        }

        return count;
    }

    public static bool HasMeaningfulContent(string trimmedValue)
    {
        foreach (var rune in trimmedValue.EnumerateRunes())
        {
            if (!Rune.IsWhiteSpace(rune))
            {
                return true;
            }
        }

        return false;
    }

    public static bool TryNormalizeRequiredFreeText(
        string? raw,
        int maxScalars,
        string fieldLabel,
        out string normalized,
        out string? error)
    {
        normalized = string.Empty;
        error = null;

        if (raw is null)
        {
            error = $"{fieldLabel} is required.";
            return false;
        }

        var trimmed = TrimCanonicalEdges(raw);
        if (trimmed.Length == 0 || !HasMeaningfulContent(trimmed))
        {
            error = $"{fieldLabel} must contain meaningful content.";
            return false;
        }

        if (UnicodeScalarCount(trimmed) > maxScalars)
        {
            error = $"{fieldLabel} must not exceed {maxScalars} Unicode scalar values.";
            return false;
        }

        normalized = trimmed;
        return true;
    }

    public static bool TryNormalizeOptionalFreeText(
        string? raw,
        int maxScalars,
        string fieldLabel,
        out string? normalized,
        out string? error)
    {
        normalized = CanonicalTrimToNull(raw);
        error = null;
        if (normalized is null)
        {
            return true;
        }

        if (!HasMeaningfulContent(normalized))
        {
            error = $"{fieldLabel} must contain meaningful content when provided.";
            return false;
        }

        if (UnicodeScalarCount(normalized) > maxScalars)
        {
            error = $"{fieldLabel} must not exceed {maxScalars} Unicode scalar values.";
            return false;
        }

        return true;
    }

    public static bool TryCanonicalizeHttpsAbsoluteUri(
        string? raw,
        out string? canonicalAbsoluteUri,
        out string? error)
    {
        canonicalAbsoluteUri = null;
        error = null;

        var trimmed = CanonicalTrimToNull(raw);
        if (trimmed is null)
        {
            return true;
        }

        foreach (var rune in trimmed.EnumerateRunes())
        {
            if (Rune.IsControl(rune) || Rune.IsWhiteSpace(rune))
            {
                error = "onlineMeetingUrl must not contain control characters or whitespace.";
                return false;
            }
        }

        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri))
        {
            error = "onlineMeetingUrl must be an absolute HTTPS URI.";
            return false;
        }

        if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            error = "onlineMeetingUrl must use the https scheme.";
            return false;
        }

        if (string.IsNullOrEmpty(uri.Host))
        {
            error = "onlineMeetingUrl must include a nonempty host.";
            return false;
        }

        if (!string.IsNullOrEmpty(uri.UserInfo))
        {
            error = "onlineMeetingUrl must not include user information.";
            return false;
        }

        var absoluteUri = uri.AbsoluteUri;
        if (UnicodeScalarCount(absoluteUri) > OnlineMeetingUrlMaxScalars)
        {
            error =
                $"onlineMeetingUrl canonical form must not exceed {OnlineMeetingUrlMaxScalars} Unicode scalar values.";
            return false;
        }

        canonicalAbsoluteUri = absoluteUri;
        return true;
    }

    public static bool TryNormalizeExternalEmail(
        string? raw,
        out string? normalized,
        out string? error)
    {
        normalized = null;
        error = null;

        var trimmed = CanonicalTrimToNull(raw);
        if (trimmed is null)
        {
            return true;
        }

        foreach (var character in trimmed)
        {
            if (character > 0x7F)
            {
                error = "email must contain ASCII characters only.";
                return false;
            }
        }

        var lower = trimmed.ToLowerInvariant();
        if (lower.Length > ExternalEmailMaxScalars)
        {
            error = $"email must not exceed {ExternalEmailMaxScalars} characters.";
            return false;
        }

        var parts = lower.Split('@');
        if (parts.Length != 2)
        {
            error = "email must contain exactly one '@'.";
            return false;
        }

        var local = parts[0];
        var domain = parts[1];
        if (local.Length is 0 or > ExternalEmailLocalMaxScalars)
        {
            error = $"email local portion length must be between 1 and {ExternalEmailLocalMaxScalars}.";
            return false;
        }

        if (!ExternalEmailLocalRegex().IsMatch(local))
        {
            error = "email local portion must be a valid ASCII dot-atom.";
            return false;
        }

        if (!ExternalEmailDomainRegex().IsMatch(domain))
        {
            error = "email domain must be a valid ASCII DNS name with at least two labels.";
            return false;
        }

        normalized = lower;
        return true;
    }

    public static bool TryNormalizeIanaTimeZoneId(
        string? raw,
        out string? normalized,
        out string? error)
    {
        normalized = null;
        error = null;

        var trimmed = CanonicalTrimToNull(raw);
        if (trimmed is null)
        {
            error = "timeZoneId is required.";
            return false;
        }

        if (UnicodeScalarCount(trimmed) > TimeZoneIdMaxScalars)
        {
            error = $"timeZoneId must not exceed {TimeZoneIdMaxScalars} Unicode scalar values.";
            return false;
        }

        if (string.Equals(trimmed, "UTC", StringComparison.Ordinal))
        {
            error = "timeZoneId must be an IANA identifier; bare 'UTC' is not accepted (use 'Etc/UTC').";
            return false;
        }

        foreach (var rune in trimmed.EnumerateRunes())
        {
            if (Rune.IsWhiteSpace(rune) || Rune.IsControl(rune))
            {
                error = "timeZoneId must not contain whitespace or control characters.";
                return false;
            }
        }

        // Windows zone IDs commonly contain spaces (already rejected) or lack '/'.
        // Require a recognized system zone whose Id matches exactly, and prefer IANA form.
        if (!TimeZoneInfo.TryFindSystemTimeZoneById(trimmed, out var zone))
        {
            error = "timeZoneId must be a recognized IANA time zone identifier.";
            return false;
        }

        if (!string.Equals(zone.Id, trimmed, StringComparison.Ordinal))
        {
            error = "timeZoneId must be a recognized IANA time zone identifier.";
            return false;
        }

        if (trimmed.Contains(' ', StringComparison.Ordinal))
        {
            error = "timeZoneId must be an IANA identifier, not a Windows time zone id.";
            return false;
        }

        // Reject Windows-only ids that somehow lack spaces (defensive): IANA V1 accepts '/' forms and Etc/UTC.
        if (!trimmed.Contains('/', StringComparison.Ordinal) &&
            !string.Equals(trimmed, "Etc/UTC", StringComparison.Ordinal))
        {
            // Allow only slash-bearing IANA ids (Etc/UTC included via slash check above is redundant).
            // Bare legacy abbreviations are rejected.
            error = "timeZoneId must be an IANA identifier (for example 'Etc/UTC' or 'Asia/Riyadh').";
            return false;
        }

        normalized = trimmed;
        return true;
    }

    public static bool TryParseRfc3339UtcInstant(
        string? raw,
        string fieldLabel,
        out DateTimeOffset utcInstant,
        out string? error)
    {
        utcInstant = default;
        error = null;

        if (string.IsNullOrWhiteSpace(raw))
        {
            error = $"{fieldLabel} is required.";
            return false;
        }

        // Reject offset-less local timestamps before any parse (no AssumeUniversal bypass).
        if (!HasExplicitUtcOffsetOrZ(raw))
        {
            error = $"{fieldLabel} must be RFC 3339 with 'Z' or an explicit numeric UTC offset.";
            return false;
        }

        // Use offset-aware 'K' formats only. Quoted 'Z' literals make ParseExact treat the
        // clock time as Unspecified/local, so a Host in UTC+03 would rewrite 09:00Z → 06:00Z.
        if (!DateTimeOffset.TryParseExact(
                raw.Trim(),
                [
                    "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFK",
                    "yyyy-MM-dd'T'HH:mm:ssK",
                ],
                CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind,
                out var parsed) &&
            !DateTimeOffset.TryParse(
                raw.Trim(),
                CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind,
                out parsed))
        {
            error = $"{fieldLabel} must be RFC 3339 with 'Z' or an explicit numeric UTC offset.";
            return false;
        }

        utcInstant = parsed.ToUniversalTime();
        return true;
    }

    private static bool HasExplicitUtcOffsetOrZ(string value)
    {
        var trimmed = value.Trim();
        if (trimmed.EndsWith('Z') || trimmed.EndsWith('z'))
        {
            return true;
        }

        // Numeric offset forms: ...+HH:MM or ...-HH:MM near the end.
        var plus = trimmed.LastIndexOf('+');
        var minus = trimmed.LastIndexOf('-');
        var index = Math.Max(plus, minus);
        if (index <= 10)
        {
            return false;
        }

        var offset = trimmed[(index + 1)..];
        return offset.Length is 4 or 5 && offset.Contains(':', StringComparison.Ordinal);
    }

    public static string EscapeIlikePattern(string value)
    {
        var builder = new StringBuilder(value.Length * 2);
        foreach (var character in value)
        {
            if (character is '\\' or '%' or '_')
            {
                builder.Append('\\');
            }

            builder.Append(character);
        }

        return builder.ToString();
    }
}
