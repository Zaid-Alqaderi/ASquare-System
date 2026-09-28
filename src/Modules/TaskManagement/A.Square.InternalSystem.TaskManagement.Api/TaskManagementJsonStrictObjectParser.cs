using System.Text.Json;
using A.Square.InternalSystem.TaskManagement.Application;

namespace A.Square.InternalSystem.TaskManagement.Api;

internal static class TaskManagementJsonStrictObjectParser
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

        var element = root.GetProperty("rowVersion");
        if (element.ValueKind != JsonValueKind.String)
        {
            error = "rowVersion must be a UUID string.";
            return false;
        }

        var raw = element.GetString();
        if (string.IsNullOrEmpty(raw) ||
            !Guid.TryParse(raw, out rowVersion) ||
            rowVersion == Guid.Empty)
        {
            error = "rowVersion must be a nonempty UUID.";
            return false;
        }

        return true;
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

    public static bool TryParseOptionalNumber(
        JsonElement root,
        string fieldName,
        HashSet<string> seen,
        out double? value,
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

        if (element.ValueKind != JsonValueKind.Number || !element.TryGetDouble(out var parsed))
        {
            error = $"{fieldName} must be a number or null.";
            return false;
        }

        value = parsed;
        return true;
    }

    public static bool TryParseRequiredInstant(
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
            error = $"{fieldName} must be an RFC 3339 timestamp string.";
            return false;
        }

        return TaskManagementFieldNormalization.TryParseRfc3339UtcInstant(
            element.GetString(),
            fieldName,
            out value,
            out error);
    }
}
