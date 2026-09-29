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

    public static bool TryNormalizeCode(string? raw, out string code, out string error)
    {
        code = (raw ?? string.Empty).Trim().ToUpperInvariant();
        error = string.Empty;
        if (!CodePattern().IsMatch(code))
        {
            error = $"code must be 2-{CodeMaxLength} characters of A-Z, 0-9 or underscore, starting with a letter.";
            return false;
        }

        return true;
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
