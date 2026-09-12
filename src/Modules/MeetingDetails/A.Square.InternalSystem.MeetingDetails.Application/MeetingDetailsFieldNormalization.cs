using System.Text;

namespace A.Square.InternalSystem.MeetingDetails.Application;

public static class MeetingDetailsFieldNormalization
{
    public const int SummaryMaxScalars = 4000;
    public const int AdditionalNotesMaxScalars = 4000;
    public const int ChildContentMaxScalars = 2000;
    public const int MaxActiveChildrenPerCollection = 100;

    private static readonly char[] CanonicalEdgeTrimChars = [' ', '\t', '\n', '\r'];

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

    public static bool ContainsForbiddenControlCharacters(string value)
    {
        foreach (var rune in value.EnumerateRunes())
        {
            if (Rune.IsControl(rune) &&
                rune.Value is not ('\t' or '\n' or '\r'))
            {
                return true;
            }
        }

        return false;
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

        if (ContainsForbiddenControlCharacters(normalized))
        {
            error = $"{fieldLabel} must not contain forbidden control characters.";
            return false;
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

        if (ContainsForbiddenControlCharacters(trimmed))
        {
            error = $"{fieldLabel} must not contain forbidden control characters.";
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
}
