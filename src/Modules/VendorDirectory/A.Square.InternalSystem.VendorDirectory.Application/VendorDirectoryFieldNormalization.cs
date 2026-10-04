using System.Text;
using System.Text.RegularExpressions;

namespace A.Square.InternalSystem.VendorDirectory.Application;

public static partial class VendorDirectoryFieldNormalization
{
    public const int DisplayNameMaxScalars = 255;
    public const int CategoryMaxScalars = 128;
    public const int DescriptionMaxScalars = 4000;
    public const int AddressMaxScalars = 1000;
    public const int InternalNotesMaxScalars = 4000;
    public const int ContactNameMaxScalars = 255;
    public const int ContactJobTitleMaxScalars = 255;
    public const int ContactEmailMaxScalars = 320;
    public const int ContactEmailLocalMaxScalars = 64;
    public const int PhoneNumberMaxScalars = 64;
    public const int ServiceNameMaxScalars = 255;
    public const int OfferingDescriptionMaxScalars = 4000;
    public const int LinkTypeMaxScalars = 64;
    public const int UrlMaxScalars = 2048;
    public const int MaxActiveContacts = 100;
    public const int MaxActiveServiceOfferings = 100;
    public const int MaxActiveLinks = 100;
    public const int DefaultPageSize = 50;
    public const int MaxPageSize = 100;

    private static readonly char[] CanonicalEdgeTrimChars = [' ', '\t', '\n', '\r'];

    [GeneratedRegex(
        @"^[a-z0-9!#$%&'*+/=?^_`{|}~-]+(?:\.[a-z0-9!#$%&'*+/=?^_`{|}~-]+)*$",
        RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex EmailLocalRegex();

    [GeneratedRegex(
        @"^[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?(?:\.[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?)+$",
        RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex EmailDomainRegex();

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

    public static bool ContainsControlCharacter(string value)
    {
        foreach (var rune in value.EnumerateRunes())
        {
            if (Rune.IsControl(rune))
            {
                return true;
            }
        }

        return false;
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

        if (ContainsControlCharacter(trimmed))
        {
            error = $"{fieldLabel} must not contain control characters.";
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

        if (ContainsControlCharacter(normalized))
        {
            error = $"{fieldLabel} must not contain control characters.";
            return false;
        }

        if (UnicodeScalarCount(normalized) > maxScalars)
        {
            error = $"{fieldLabel} must not exceed {maxScalars} Unicode scalar values.";
            return false;
        }

        return true;
    }

    public static bool TryNormalizeOptionalEmail(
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
        if (lower.Length > ContactEmailMaxScalars)
        {
            error = $"email must not exceed {ContactEmailMaxScalars} characters.";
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
        if (local.Length is 0 or > ContactEmailLocalMaxScalars)
        {
            error = $"email local portion length must be between 1 and {ContactEmailLocalMaxScalars}.";
            return false;
        }

        if (!EmailLocalRegex().IsMatch(local))
        {
            error = "email local portion must be a valid ASCII dot-atom.";
            return false;
        }

        if (!EmailDomainRegex().IsMatch(domain))
        {
            error = "email domain must be a valid ASCII DNS name with at least two labels.";
            return false;
        }

        normalized = lower;
        return true;
    }

    public static bool TryCanonicalizeHttpsAbsoluteUri(
        string? raw,
        out string? canonicalAbsoluteUri,
        out string? error)
    {
        canonicalAbsoluteUri = null;
        error = null;

        if (!TryNormalizeRequiredFreeText(raw, UrlMaxScalars, "url", out var trimmed, out error))
        {
            return false;
        }

        foreach (var rune in trimmed.EnumerateRunes())
        {
            if (Rune.IsWhiteSpace(rune))
            {
                error = "url must not contain whitespace.";
                return false;
            }
        }

        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) || uri is null)
        {
            error = "url must be an absolute HTTPS URI.";
            return false;
        }

        if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            error = "url must use the https scheme.";
            return false;
        }

        if (string.IsNullOrEmpty(uri.Host))
        {
            error = "url must include a nonempty host.";
            return false;
        }

        if (!string.IsNullOrEmpty(uri.UserInfo))
        {
            error = "url must not include user information.";
            return false;
        }

        var absoluteUri = uri.AbsoluteUri;
        if (UnicodeScalarCount(absoluteUri) > UrlMaxScalars)
        {
            error = $"url canonical form must not exceed {UrlMaxScalars} Unicode scalar values.";
            return false;
        }

        canonicalAbsoluteUri = absoluteUri;
        return true;
    }

    public static bool TryGetSkipOffset(int page, int pageSize, out int offset, out string error)
    {
        offset = 0;
        error = string.Empty;
        if (page < 1)
        {
            error = "page must be >= 1.";
            return false;
        }

        if (pageSize is < 1 or > MaxPageSize)
        {
            error = $"pageSize must be between 1 and {MaxPageSize}.";
            return false;
        }

        try
        {
            offset = checked((page - 1) * pageSize);
            return true;
        }
        catch (OverflowException)
        {
            error = "page and pageSize combination exceeds the supported offset range.";
            return false;
        }
    }
}
