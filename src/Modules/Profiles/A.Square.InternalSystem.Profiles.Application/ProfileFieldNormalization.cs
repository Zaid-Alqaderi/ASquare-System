using System.Text;

namespace A.Square.InternalSystem.Profiles.Application;

public static class ProfileFieldNormalization
{
    private static readonly char[] CanonicalEdgeTrimChars = [' ', '\t', '\n', '\r'];

    public static string? CanonicalTrimToNull(string? value)
    {
        if (value is null)
        {
            return null;
        }

        var trimmed = value.Trim(CanonicalEdgeTrimChars);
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

    public static bool TryNormalizeBiography(string? raw, out string? normalized, out string? error)
    {
        normalized = CanonicalTrimToNull(raw);
        error = null;
        if (normalized is null)
        {
            return true;
        }

        if (UnicodeScalarCount(normalized) > 2000)
        {
            error = "Professional biography must not exceed 2000 Unicode scalar values.";
            return false;
        }

        return true;
    }

    public static bool TryNormalizeWorkPhone(string? raw, out string? normalized, out string? error)
    {
        normalized = CanonicalTrimToNull(raw);
        error = null;
        if (normalized is null)
        {
            return true;
        }

        if (UnicodeScalarCount(normalized) > 32)
        {
            error = "Work phone must not exceed 32 Unicode scalar values.";
            return false;
        }

        var digitCount = 0;
        for (var index = 0; index < normalized.Length; index++)
        {
            var character = normalized[index];
            if (character == '+')
            {
                if (index != 0)
                {
                    error = "Work phone may contain '+' only as the first character.";
                    return false;
                }

                continue;
            }

            if (character is ' ' or '-' or '(' or ')')
            {
                continue;
            }

            if (character is >= '0' and <= '9')
            {
                digitCount++;
                continue;
            }

            error = "Work phone contains an invalid character.";
            return false;
        }

        if (digitCount is < 7 or > 15)
        {
            error = "Work phone must contain between 7 and 15 ASCII digits.";
            return false;
        }

        return true;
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
