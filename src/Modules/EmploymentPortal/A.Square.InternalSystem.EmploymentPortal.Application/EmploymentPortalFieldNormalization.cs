using System.Net.Mail;
using System.Text;
using A.Square.InternalSystem.EmploymentPortal.Domain;
using A.Square.InternalSystem.Domain.Abstractions.Authorization;

namespace A.Square.InternalSystem.EmploymentPortal.Application;

public static class EmploymentPortalFieldNormalization
{
    public const int DisplayNameMaxScalars = 255;
    public const int WorkEmailMaxScalars = 320;
    public const int JobTitleMaxScalars = 255;
    public const int ReasonMaxScalars = 1000;
    public const int RoleCodeMaxScalars = 64;
    public const int GenderMaxScalars = 16;
    public const int SearchMaxScalars = 100;
    public const int DefaultPageSize = 50;
    public const int MaxPageSize = 100;

    private static readonly char[] CanonicalEdgeTrimChars = [' ', '\t', '\n', '\r'];

    public static string TrimCanonicalEdges(string value) => value.Trim(CanonicalEdgeTrimChars);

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

    public static bool TryNormalizeRequired(
        string? value,
        int maxScalars,
        string label,
        out string normalized,
        out string error)
    {
        normalized = string.Empty;
        error = string.Empty;
        if (value is null)
        {
            error = $"The {label} is required.";
            return false;
        }

        var trimmed = TrimCanonicalEdges(value);
        if (trimmed.Length == 0)
        {
            error = $"The {label} is required.";
            return false;
        }

        if (ContainsControlCharacter(trimmed) || UnicodeScalarCount(trimmed) > maxScalars)
        {
            error = $"The {label} is invalid.";
            return false;
        }

        normalized = trimmed;
        return true;
    }

    public static bool TryNormalizeWorkEmail(string? value, out string normalized, out string error)
    {
        if (!TryNormalizeRequired(value, WorkEmailMaxScalars, "work email", out normalized, out error))
        {
            return false;
        }

        if (!MailAddress.TryCreate(normalized, out var address)
            || address is null
            || !string.Equals(address.Address, normalized, StringComparison.OrdinalIgnoreCase))
        {
            error = "The work email is invalid.";
            normalized = string.Empty;
            return false;
        }

        normalized = address.Address;
        return true;
    }

    public static string NormalizeWorkEmailKey(string workEmail) =>
        TrimCanonicalEdges(workEmail).ToUpperInvariant();

    public static bool TryNormalizeGender(string? value, out string normalized, out string error)
    {
        if (!TryNormalizeRequired(value, GenderMaxScalars, "gender", out var trimmed, out error))
        {
            normalized = string.Empty;
            return false;
        }

        normalized = trimmed switch
        {
            var code when string.Equals(code, "Female", StringComparison.OrdinalIgnoreCase) => "Female",
            var code when string.Equals(code, "Male", StringComparison.OrdinalIgnoreCase) => "Male",
            _ => string.Empty,
        };

        if (normalized.Length == 0)
        {
            error = "The gender must be 'Female' or 'Male'.";
            return false;
        }

        return true;
    }

    public static bool TryNormalizeRoleCode(string? value, out string normalized, out string error)
    {
        if (!TryNormalizeRequired(value, RoleCodeMaxScalars, "role code", out var trimmed, out error))
        {
            normalized = string.Empty;
            return false;
        }

        normalized = CanonicalizeRoleCode(trimmed);
        if (normalized is not (
            RoleCodes.Employee
            or RoleCodes.HeadOfDepartment
            or RoleCodes.Administration
            or RoleCodes.CEO))
        {
            error = "The role code is invalid.";
            normalized = string.Empty;
            return false;
        }

        return true;
    }

    public static string CanonicalizeRoleCode(string roleCode) =>
        roleCode switch
        {
            var code when string.Equals(code, RoleCodes.Employee, StringComparison.OrdinalIgnoreCase)
                => RoleCodes.Employee,
            var code when string.Equals(code, RoleCodes.HeadOfDepartment, StringComparison.OrdinalIgnoreCase)
                => RoleCodes.HeadOfDepartment,
            var code when string.Equals(code, RoleCodes.Administration, StringComparison.OrdinalIgnoreCase)
                => RoleCodes.Administration,
            var code when string.Equals(code, RoleCodes.CEO, StringComparison.OrdinalIgnoreCase)
                => RoleCodes.CEO,
            _ => roleCode,
        };
}
