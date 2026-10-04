using System.Text.Json;
using A.Square.InternalSystem.EmploymentPortal.Application;

namespace A.Square.InternalSystem.EmploymentPortal.Api;

internal static class EmploymentPortalJsonStrictObjectParser
{
    public static bool TryValidateObject(
        JsonElement element,
        HashSet<string> allowed,
        string objectLabel,
        out HashSet<string> seen,
        out string error)
    {
        seen = new HashSet<string>(StringComparer.Ordinal);
        error = string.Empty;
        if (element.ValueKind != JsonValueKind.Object)
        {
            error = $"{objectLabel} must be an object.";
            return false;
        }

        foreach (var property in element.EnumerateObject())
        {
            if (!seen.Add(property.Name))
            {
                error = $"Duplicate property '{property.Name}' is not allowed.";
                return false;
            }

            if (!allowed.Contains(property.Name))
            {
                error = $"Unknown or forbidden property '{property.Name}'.";
                return false;
            }
        }

        return true;
    }

    public static bool TryParseRequiredString(
        JsonElement root,
        string fieldName,
        HashSet<string> seen,
        out string? value,
        out string error)
    {
        value = null;
        error = string.Empty;
        if (!seen.Contains(fieldName))
        {
            error = $"{fieldName} is required.";
            return false;
        }

        var element = root.GetProperty(fieldName);
        if (element.ValueKind != JsonValueKind.String)
        {
            error = $"{fieldName} must be a string.";
            return false;
        }

        value = element.GetString();
        return true;
    }

    public static bool TryParseOptionalString(
        JsonElement root,
        string fieldName,
        HashSet<string> seen,
        out string? value,
        out string error)
    {
        value = null;
        error = string.Empty;
        if (!seen.Contains(fieldName))
        {
            return true;
        }

        var element = root.GetProperty(fieldName);
        if (element.ValueKind == JsonValueKind.Null)
        {
            return true;
        }

        if (element.ValueKind != JsonValueKind.String)
        {
            error = $"{fieldName} must be a string or null.";
            return false;
        }

        value = element.GetString();
        return true;
    }

    public static bool TryParseStringArray(
        JsonElement root,
        string fieldName,
        HashSet<string> seen,
        bool required,
        out IReadOnlyList<string> values,
        out string error)
    {
        values = [];
        error = string.Empty;
        if (!seen.Contains(fieldName))
        {
            if (required)
            {
                error = $"{fieldName} is required.";
                return false;
            }

            return true;
        }

        var element = root.GetProperty(fieldName);
        if (element.ValueKind != JsonValueKind.Array)
        {
            error = $"{fieldName} must be an array of strings.";
            return false;
        }

        var list = new List<string>();
        foreach (var item in element.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.String || item.GetString() is not { } value)
            {
                error = $"{fieldName} must be an array of strings.";
                return false;
            }

            list.Add(value);
        }

        values = list;
        return true;
    }

    public static bool TryParseRowVersion(
        JsonElement root,
        HashSet<string> seen,
        out Guid rowVersion,
        out string error)
    {
        rowVersion = Guid.Empty;
        error = string.Empty;
        if (!seen.Contains("rowVersion"))
        {
            error = "rowVersion is required.";
            return false;
        }

        return TryParseGuidProperty(root, "rowVersion", out rowVersion, out error);
    }

    public static bool TryParseRequiredGuid(
        JsonElement root,
        string fieldName,
        HashSet<string> seen,
        out Guid id,
        out string error)
    {
        id = Guid.Empty;
        error = string.Empty;
        if (!seen.Contains(fieldName))
        {
            error = $"{fieldName} is required.";
            return false;
        }

        return TryParseGuidProperty(root, fieldName, out id, out error);
    }

    public static bool TryParseOptionalGuid(
        JsonElement root,
        string fieldName,
        HashSet<string> seen,
        out Guid? id,
        out string error)
    {
        id = null;
        error = string.Empty;
        if (!seen.Contains(fieldName))
        {
            return true;
        }

        var element = root.GetProperty(fieldName);
        if (element.ValueKind == JsonValueKind.Null)
        {
            return true;
        }

        if (element.ValueKind != JsonValueKind.String)
        {
            error = $"{fieldName} must be a UUID string or null.";
            return false;
        }

        var raw = element.GetString();
        if (string.IsNullOrEmpty(raw) || !Guid.TryParse(raw, out var parsed) || parsed == Guid.Empty)
        {
            error = $"{fieldName} must be a nonempty UUID.";
            return false;
        }

        id = parsed;
        return true;
    }

    public static bool TryParseRequiredDateTimeOffset(
        JsonElement root,
        string fieldName,
        HashSet<string> seen,
        out DateTimeOffset value,
        out string error)
    {
        value = default;
        error = string.Empty;
        if (!seen.Contains(fieldName))
        {
            error = $"{fieldName} is required.";
            return false;
        }

        var element = root.GetProperty(fieldName);
        if (element.ValueKind != JsonValueKind.String)
        {
            error = $"{fieldName} must be an ISO-8601 timestamp string.";
            return false;
        }

        var raw = element.GetString();
        if (string.IsNullOrEmpty(raw) || !DateTimeOffset.TryParse(raw, out value))
        {
            error = $"{fieldName} must be a valid timestamp.";
            return false;
        }

        return true;
    }

    private static bool TryParseGuidProperty(
        JsonElement root,
        string fieldName,
        out Guid id,
        out string error)
    {
        id = Guid.Empty;
        error = string.Empty;
        var element = root.GetProperty(fieldName);
        if (element.ValueKind != JsonValueKind.String)
        {
            error = $"{fieldName} must be a UUID string.";
            return false;
        }

        var raw = element.GetString();
        if (string.IsNullOrEmpty(raw) || !Guid.TryParse(raw, out id) || id == Guid.Empty)
        {
            error = $"{fieldName} must be a nonempty UUID.";
            return false;
        }

        return true;
    }
}
