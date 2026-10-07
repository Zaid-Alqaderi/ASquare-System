using System.Text;
using System.Text.RegularExpressions;
using A.Square.InternalSystem.Domain.Abstractions.Authorization;

namespace A.Square.InternalSystem.Organization.Application;

/// <summary>Input rules for committee management (D-042).</summary>
public static partial class CommitteeInputValidation
{
    public const int CodeMaxLength = 64;
    public const int DisplayNameMaxLength = 200;
    public const int DescriptionMaxLength = 2000;
    public const int MaxPermissionsPerRequest = 100;

    private const string FallbackCodeBase = "COMMITTEE";

    /// <summary>
    /// Derives a machine code from a committee's display name (the CEO no longer supplies one). The result always
    /// matches <see cref="CodePattern"/>; the caller is responsible for resolving collisions with
    /// <see cref="BuildCodeCandidate"/>.
    /// </summary>
    public static string BuildCodeBase(string displayName)
    {
        var builder = new StringBuilder(CodeMaxLength);
        foreach (var character in displayName.ToUpperInvariant())
        {
            if (character is >= 'A' and <= 'Z' or >= '0' and <= '9')
            {
                builder.Append(character);
            }
            else if (builder.Length > 0 && builder[^1] != '_')
            {
                builder.Append('_');
            }

            if (builder.Length == CodeMaxLength)
            {
                break;
            }
        }

        var code = builder.ToString().Trim('_');
        if (code.Length == 0)
        {
            code = FallbackCodeBase;
        }
        else if (code[0] is < 'A' or > 'Z')
        {
            code = FallbackCodeBase + "_" + code;
        }

        if (code.Length > CodeMaxLength)
        {
            code = code[..CodeMaxLength].TrimEnd('_');
        }

        if (code.Length < 2)
        {
            code = code.PadRight(2, 'X');
        }

        return code;
    }

    /// <summary>Appends a numeric disambiguator to a code base for the Nth collision, trimming to stay in range.</summary>
    public static string BuildCodeCandidate(string codeBase, int attempt)
    {
        if (attempt <= 0)
        {
            return codeBase;
        }

        var suffix = "_" + attempt;
        var maxBaseLength = CodeMaxLength - suffix.Length;
        var trimmedBase = codeBase.Length > maxBaseLength ? codeBase[..maxBaseLength] : codeBase;
        return trimmedBase + suffix;
    }

    public static bool TryNormalizeDisplayName(string? raw, out string displayName, out string error)
    {
        displayName = (raw ?? string.Empty).Trim();
        error = string.Empty;
        if (displayName.Length == 0 || displayName.Length > DisplayNameMaxLength || HasControlCharacter(displayName))
        {
            error = $"displayName is required and must be at most {DisplayNameMaxLength} characters.";
            return false;
        }

        return true;
    }

    public static bool TryNormalizeDescription(string? raw, out string? description, out string error)
    {
        var trimmed = raw?.Trim();
        description = string.IsNullOrEmpty(trimmed) ? null : trimmed;
        error = string.Empty;
        if (description is not null
            && (description.Length > DescriptionMaxLength
                || description.Any(character => char.IsControl(character) && character is not ('\n' or '\r' or '\t'))))
        {
            error = $"description must be at most {DescriptionMaxLength} characters.";
            return false;
        }

        return true;
    }

    /// <summary>Validates against the code-owned catalog and returns a distinct, ordinal-sorted set.</summary>
    public static bool TryNormalizePermissionCodes(
        IReadOnlyList<string>? raw,
        out IReadOnlyList<string> codes,
        out string error)
    {
        codes = [];
        error = string.Empty;
        raw ??= [];
        if (raw.Count > MaxPermissionsPerRequest)
        {
            error = $"At most {MaxPermissionsPerRequest} permission codes may be supplied.";
            return false;
        }

        var unknown = raw.Where(code => code is null || !PermissionCodes.IsKnown(code)).ToArray();
        if (unknown.Length > 0)
        {
            error = "Unknown permission code(s): " + string.Join(", ", unknown.Select(code => code ?? "null"));
            return false;
        }

        codes = raw.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
        return true;
    }

    private static bool HasControlCharacter(string value) => value.Any(char.IsControl);

    [GeneratedRegex("^[A-Z][A-Z0-9_]{1,63}$", RegexOptions.CultureInvariant)]
    private static partial Regex CodePattern();
}
