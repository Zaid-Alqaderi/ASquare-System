using System.Globalization;
using A.Square.InternalSystem.TaskManagement.Domain;

namespace A.Square.InternalSystem.TaskManagement.Application;

public static class TaskManagementFieldNormalization
{
    public const int TitleMaxLength = 255;
    public const int DescriptionMaxLength = 4000;
    public const int RejectionReasonMaxLength = 4000;
    public const int TimeZoneIdMaxLength = 128;
    public const int DefaultPageSize = 50;
    public const int MaxPageSize = 100;

    private static readonly char[] EdgeTrimChars = [' ', '\t', '\n', '\r'];

    public static bool TryGetSkipOffset(int page, int pageSize, out int skip, out string error)
    {
        skip = 0;
        error = string.Empty;
        try
        {
            skip = checked((page - 1) * pageSize);
            return true;
        }
        catch (OverflowException)
        {
            error = "page and pageSize produce an offset that is too large.";
            return false;
        }
    }

    public static bool TryNormalizeTitle(string? raw, out string normalized, out string error)
    {
        normalized = string.Empty;
        error = string.Empty;
        if (raw is null)
        {
            error = "title is required.";
            return false;
        }

        var trimmed = raw.Trim(EdgeTrimChars);
        if (trimmed.Length == 0)
        {
            error = "title must contain meaningful content.";
            return false;
        }

        if (trimmed.Length > TitleMaxLength || trimmed.Any(char.IsControl))
        {
            error = "title is invalid.";
            return false;
        }

        normalized = trimmed;
        return true;
    }

    public static bool TryNormalizeOptionalDescription(string? raw, out string? normalized, out string error)
    {
        normalized = null;
        error = string.Empty;
        if (raw is null)
        {
            return true;
        }

        var trimmed = raw.Trim(EdgeTrimChars);
        if (trimmed.Length == 0)
        {
            return true;
        }

        if (trimmed.Length > DescriptionMaxLength || trimmed.Any(char.IsControl))
        {
            error = "description is invalid.";
            return false;
        }

        normalized = trimmed;
        return true;
    }

    public static bool TryNormalizeRejectionReason(string? raw, out string normalized, out string error)
    {
        normalized = string.Empty;
        error = string.Empty;
        if (raw is null)
        {
            error = "reason is required.";
            return false;
        }

        var trimmed = raw.Trim(EdgeTrimChars);
        if (trimmed.Length == 0)
        {
            error = "reason must contain meaningful content.";
            return false;
        }

        if (trimmed.Length > RejectionReasonMaxLength || trimmed.Any(char.IsControl))
        {
            error = "reason is invalid.";
            return false;
        }

        normalized = trimmed;
        return true;
    }

    public static bool TryNormalizePriority(string? raw, out string normalized, out string error)
    {
        normalized = string.Empty;
        error = string.Empty;
        if (raw is null || !TaskPriorities.All.Contains(raw))
        {
            error = "priority must be Low, Normal, High, or Urgent.";
            return false;
        }

        normalized = raw;
        return true;
    }

    public static bool TryNormalizeIanaTimeZoneId(string? raw, out string normalized, out string error)
    {
        normalized = string.Empty;
        error = string.Empty;
        if (raw is null)
        {
            error = "timeZoneId is required.";
            return false;
        }

        var trimmed = raw.Trim(EdgeTrimChars);
        if (trimmed.Length == 0)
        {
            error = "timeZoneId is required.";
            return false;
        }

        if (trimmed.Length > TimeZoneIdMaxLength)
        {
            error = $"timeZoneId must not exceed {TimeZoneIdMaxLength} characters.";
            return false;
        }

        if (string.Equals(trimmed, "UTC", StringComparison.Ordinal))
        {
            error = "timeZoneId must be an IANA identifier; bare 'UTC' is not accepted (use 'Etc/UTC').";
            return false;
        }

        if (!TimeZoneInfo.TryFindSystemTimeZoneById(trimmed, out var zone) ||
            !string.Equals(zone.Id, trimmed, StringComparison.Ordinal))
        {
            error = "timeZoneId must be a recognized IANA time zone identifier.";
            return false;
        }

        if (trimmed.Contains(' ', StringComparison.Ordinal))
        {
            error = "timeZoneId must be an IANA identifier, not a Windows time zone id.";
            return false;
        }

        if (!trimmed.Contains('/', StringComparison.Ordinal))
        {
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
        out string error)
    {
        utcInstant = default;
        error = string.Empty;

        if (string.IsNullOrWhiteSpace(raw))
        {
            error = $"{fieldLabel} is required.";
            return false;
        }

        var trimmed = raw.Trim();
        if (!HasExplicitUtcOffsetOrZ(trimmed))
        {
            error = $"{fieldLabel} must be RFC 3339 with 'Z' or an explicit numeric UTC offset.";
            return false;
        }

        if (!DateTimeOffset.TryParseExact(
                trimmed,
                [
                    "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFK",
                    "yyyy-MM-dd'T'HH:mm:ssK",
                ],
                CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind,
                out var parsed) &&
            !DateTimeOffset.TryParse(
                trimmed,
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

    private static bool HasExplicitUtcOffsetOrZ(string raw)
    {
        if (raw.EndsWith('Z') || raw.EndsWith('z'))
        {
            return true;
        }

        var plus = raw.LastIndexOf('+');
        var minus = raw.LastIndexOf('-');
        var separator = Math.Max(plus, minus);
        if (separator <= 0)
        {
            return false;
        }

        var tIndex = raw.IndexOf('T');
        return tIndex >= 0 && separator > tIndex;
    }
}
