using System.Globalization;
using System.Text.Json;
using A.Square.InternalSystem.Calendar.Application;
using A.Square.InternalSystem.Calendar.Domain;

namespace A.Square.InternalSystem.Calendar.Api;

internal static class CalendarPatchJsonParser
{
    public static bool TryParse(
        JsonElement root,
        string entryType,
        out CalendarPatchDocument? document,
        out string error)
    {
        document = null;
        error = string.Empty;

        if (root.ValueKind != JsonValueKind.Object)
        {
            error = "PATCH body must be a JSON object.";
            return false;
        }

        var allowed = CalendarJsonPropertyAllowlists.PatchAllowedProperties(entryType);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var title = OptionalPatchString.Omitted;
        var description = OptionalPatchString.Omitted;
        var clientNameSnapshot = OptionalPatchString.Omitted;
        var isAllDay = OptionalPatchBool.Omitted;
        var startDate = OptionalPatchDateOnly.Omitted;
        var endDate = OptionalPatchDateOnly.Omitted;
        var startsAt = OptionalPatchInstant.Omitted;
        var endsAt = OptionalPatchInstant.Omitted;
        var timeZoneId = OptionalPatchString.Omitted;
        var locationType = OptionalPatchString.Omitted;
        var locationText = OptionalPatchString.Omitted;
        var onlineMeetingUrl = OptionalPatchString.Omitted;
        Guid? rowVersion = null;

        foreach (var property in root.EnumerateObject())
        {
            if (!seen.Add(property.Name))
            {
                error = $"Duplicate property '{property.Name}' is not allowed.";
                return false;
            }

            if (CalendarJsonPropertyAllowlists.AlwaysImmutablePatch.Contains(property.Name))
            {
                error = $"Property '{property.Name}' is immutable.";
                return false;
            }

            if (!allowed.Contains(property.Name))
            {
                error = $"Unknown or forbidden property '{property.Name}'.";
                return false;
            }

            switch (property.Name)
            {
                case "rowVersion":
                    if (property.Value.ValueKind != JsonValueKind.String ||
                        !Guid.TryParse(property.Value.GetString(), out var parsed) ||
                        parsed == Guid.Empty)
                    {
                        error = "rowVersion must be a nonempty UUID.";
                        return false;
                    }

                    rowVersion = parsed;
                    break;

                case "title":
                    if (!TryReadRequiredPatchString(property.Value, "title", out title, out error))
                    {
                        return false;
                    }

                    break;

                case "description":
                    if (!TryReadOptionalPatchString(property.Value, "description", out description, out error))
                    {
                        return false;
                    }

                    break;

                case "clientNameSnapshot":
                    if (!TryReadRequiredPatchString(property.Value, "clientNameSnapshot", out clientNameSnapshot, out error))
                    {
                        return false;
                    }

                    break;

                case "isAllDay":
                    if (property.Value.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                    {
                        error = "isAllDay must be a boolean.";
                        return false;
                    }

                    isAllDay = OptionalPatchBool.FromValue(property.Value.GetBoolean());
                    break;

                case "startDate":
                    if (!TryReadOptionalPatchDate(property.Value, "startDate", out startDate, out error))
                    {
                        return false;
                    }

                    break;

                case "endDate":
                    if (!TryReadOptionalPatchDate(property.Value, "endDate", out endDate, out error))
                    {
                        return false;
                    }

                    break;

                case "startsAt":
                    if (!TryReadOptionalPatchInstant(property.Value, "startsAt", out startsAt, out error))
                    {
                        return false;
                    }

                    break;

                case "endsAt":
                    if (!TryReadOptionalPatchInstant(property.Value, "endsAt", out endsAt, out error))
                    {
                        return false;
                    }

                    break;

                case "timeZoneId":
                    if (!TryReadOptionalPatchString(property.Value, "timeZoneId", out timeZoneId, out error))
                    {
                        return false;
                    }

                    break;

                case "locationType":
                    if (!TryReadRequiredPatchString(property.Value, "locationType", out locationType, out error))
                    {
                        return false;
                    }

                    break;

                case "locationText":
                    if (!TryReadOptionalPatchString(property.Value, "locationText", out locationText, out error))
                    {
                        return false;
                    }

                    break;

                case "onlineMeetingUrl":
                    if (property.Value.ValueKind == JsonValueKind.Null)
                    {
                        onlineMeetingUrl = OptionalPatchString.FromNull();
                        break;
                    }

                    if (property.Value.ValueKind != JsonValueKind.String)
                    {
                        error = "onlineMeetingUrl must be a string or null.";
                        return false;
                    }

                    if (!CalendarFieldNormalization.TryCanonicalizeHttpsAbsoluteUri(
                            property.Value.GetString(),
                            out var canonical,
                            out var urlError))
                    {
                        error = urlError ?? "onlineMeetingUrl is invalid.";
                        return false;
                    }

                    onlineMeetingUrl = canonical is null
                        ? OptionalPatchString.FromNull()
                        : OptionalPatchString.FromString(canonical);
                    break;
            }
        }

        if (rowVersion is null)
        {
            error = "rowVersion is required.";
            return false;
        }

        document = new CalendarPatchDocument
        {
            RowVersion = rowVersion.Value,
            Title = title,
            Description = description,
            ClientNameSnapshot = clientNameSnapshot,
            IsAllDay = isAllDay,
            StartDate = startDate,
            EndDate = endDate,
            StartsAt = startsAt,
            EndsAt = endsAt,
            TimeZoneId = timeZoneId,
            LocationType = locationType,
            LocationText = locationText,
            OnlineMeetingUrl = onlineMeetingUrl,
        };

        if (!document.HasAnyMutableProperty)
        {
            error = "At least one mutable property is required.";
            return false;
        }

        return true;
    }

    private static bool TryReadRequiredPatchString(
        JsonElement value,
        string name,
        out OptionalPatchString result,
        out string error)
    {
        result = OptionalPatchString.Omitted;
        error = string.Empty;
        if (value.ValueKind == JsonValueKind.Null)
        {
            error = $"{name} cannot be null.";
            return false;
        }

        if (value.ValueKind != JsonValueKind.String)
        {
            error = $"{name} must be a string.";
            return false;
        }

        result = OptionalPatchString.FromString(value.GetString()!);
        return true;
    }

    private static bool TryReadOptionalPatchString(
        JsonElement value,
        string name,
        out OptionalPatchString result,
        out string error)
    {
        result = OptionalPatchString.Omitted;
        error = string.Empty;
        if (value.ValueKind == JsonValueKind.Null)
        {
            result = OptionalPatchString.FromNull();
            return true;
        }

        if (value.ValueKind != JsonValueKind.String)
        {
            error = $"{name} must be a string or null.";
            return false;
        }

        result = OptionalPatchString.FromString(value.GetString()!);
        return true;
    }

    private static bool TryReadOptionalPatchDate(
        JsonElement value,
        string name,
        out OptionalPatchDateOnly result,
        out string error)
    {
        result = OptionalPatchDateOnly.Omitted;
        error = string.Empty;
        if (value.ValueKind == JsonValueKind.Null)
        {
            result = OptionalPatchDateOnly.FromNull();
            return true;
        }

        if (value.ValueKind != JsonValueKind.String ||
            !DateOnly.TryParseExact(
                value.GetString(),
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var parsed))
        {
            error = $"{name} must be an ISO date string (yyyy-MM-dd) or null.";
            return false;
        }

        result = OptionalPatchDateOnly.FromValue(parsed);
        return true;
    }

    private static bool TryReadOptionalPatchInstant(
        JsonElement value,
        string name,
        out OptionalPatchInstant result,
        out string error)
    {
        result = OptionalPatchInstant.Omitted;
        error = string.Empty;
        if (value.ValueKind == JsonValueKind.Null)
        {
            result = OptionalPatchInstant.FromNull();
            return true;
        }

        if (value.ValueKind != JsonValueKind.String)
        {
            error = $"{name} must be an RFC 3339 timestamp string or null.";
            return false;
        }

        if (!CalendarFieldNormalization.TryParseRfc3339UtcInstant(
                value.GetString() ?? string.Empty,
                name,
                out var parsed,
                out var parseError))
        {
            error = parseError ?? $"{name} must be an RFC 3339 timestamp string or null.";
            return false;
        }

        result = OptionalPatchInstant.FromValue(parsed);
        return true;
    }
}
