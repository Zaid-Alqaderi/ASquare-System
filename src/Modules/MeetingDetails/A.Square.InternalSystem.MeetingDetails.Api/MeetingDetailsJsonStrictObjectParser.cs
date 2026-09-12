using System.Globalization;
using System.Text.Json;
using A.Square.InternalSystem.MeetingDetails.Application;

namespace A.Square.InternalSystem.MeetingDetails.Api;

internal static class MeetingDetailsJsonStrictObjectParser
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
            error = $"{objectLabel} items must be objects.";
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

    public static bool TryParseOptionalString(
        JsonElement value,
        string fieldName,
        out string? parsed,
        out string error)
    {
        parsed = null;
        error = string.Empty;
        if (value.ValueKind == JsonValueKind.Null)
        {
            return true;
        }

        if (value.ValueKind != JsonValueKind.String)
        {
            error = $"{fieldName} must be a string or null.";
            return false;
        }

        parsed = value.GetString();
        return true;
    }

    public static bool TryParseOwnerEmployeeId(
        JsonElement value,
        out Guid? ownerEmployeeId,
        out string error)
    {
        ownerEmployeeId = null;
        error = string.Empty;
        if (value.ValueKind == JsonValueKind.Null)
        {
            return true;
        }

        if (value.ValueKind != JsonValueKind.String)
        {
            error = MeetingDetailsAggregateValidation.OwnerMustBeActiveDetail;
            return false;
        }

        var raw = value.GetString();
        if (string.IsNullOrEmpty(raw) ||
            !Guid.TryParse(raw, out var parsed) ||
            parsed == Guid.Empty)
        {
            error = MeetingDetailsAggregateValidation.OwnerMustBeActiveDetail;
            return false;
        }

        ownerEmployeeId = parsed;
        return true;
    }

    public static bool TryParseDueDate(
        JsonElement value,
        out DateOnly? dueDate,
        out string error)
    {
        dueDate = null;
        error = string.Empty;
        if (value.ValueKind == JsonValueKind.Null)
        {
            return true;
        }

        if (value.ValueKind != JsonValueKind.String)
        {
            error = "dueDate must be a string or null.";
            return false;
        }

        var raw = value.GetString();
        if (raw is null ||
            !DateOnly.TryParseExact(
                raw,
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var parsed))
        {
            error = "dueDate must be an ISO date string (yyyy-MM-dd).";
            return false;
        }

        dueDate = parsed;
        return true;
    }

    public static bool TryParseRowVersion(
        JsonElement value,
        out Guid rowVersion,
        out string error)
    {
        rowVersion = Guid.Empty;
        error = string.Empty;
        if (value.ValueKind != JsonValueKind.String)
        {
            error = "rowVersion must be a nonempty UUID string.";
            return false;
        }

        var raw = value.GetString();
        if (string.IsNullOrEmpty(raw) ||
            !Guid.TryParse(raw, out rowVersion) ||
            rowVersion == Guid.Empty)
        {
            error = "rowVersion must be a nonempty UUID string.";
            return false;
        }

        return true;
    }
}
