using System.Globalization;
using System.Text.Json;
using A.Square.InternalSystem.Calendar.Application;
using A.Square.InternalSystem.Calendar.Domain;

namespace A.Square.InternalSystem.Calendar.Api;

internal static class CalendarCreateJsonParser
{
    public static bool TryParse(JsonElement root, out CalendarCreateDocument? document, out string error)
    {
        document = null;
        error = string.Empty;

        if (root.ValueKind != JsonValueKind.Object)
        {
            error = "Create body must be a JSON object.";
            return false;
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        string? entryType = null;
        foreach (var property in root.EnumerateObject())
        {
            if (!seen.Add(property.Name))
            {
                error = $"Duplicate property '{property.Name}' is not allowed.";
                return false;
            }

            if (property.Name == "entryType")
            {
                if (property.Value.ValueKind != JsonValueKind.String ||
                    string.IsNullOrEmpty(property.Value.GetString()))
                {
                    error = "entryType must be a nonempty string.";
                    return false;
                }

                entryType = property.Value.GetString();
            }
        }

        if (entryType is null)
        {
            error = "entryType is required.";
            return false;
        }

        if (!CalendarEntryTypes.All.Contains(entryType))
        {
            error = "entryType is invalid.";
            return false;
        }

        var allowed = CalendarJsonPropertyAllowlists.CreateAllowedProperties(entryType);
        var forbidden = CalendarJsonPropertyAllowlists.CreateForbiddenProperties(entryType);
        foreach (var name in seen)
        {
            if (forbidden.Contains(name))
            {
                error = $"Property '{name}' is forbidden for {entryType}.";
                return false;
            }

            if (!allowed.Contains(name))
            {
                error = $"Unknown or forbidden property '{name}'.";
                return false;
            }
        }

        foreach (var required in CalendarJsonPropertyAllowlists.CommonCreateRequired)
        {
            if (!seen.Contains(required))
            {
                error = $"{required} is required.";
                return false;
            }
        }

        switch (entryType)
        {
            case CalendarEntryTypes.DepartmentMeeting:
                if (!seen.Contains("departmentId"))
                {
                    error = "departmentId is required.";
                    return false;
                }

                break;

            case CalendarEntryTypes.Project:
                if (!seen.Contains("projectScope"))
                {
                    error = "projectScope is required.";
                    return false;
                }

                break;

            case CalendarEntryTypes.ClientMeeting:
                if (!seen.Contains("clientNameSnapshot"))
                {
                    error = "clientNameSnapshot is required.";
                    return false;
                }

                break;
        }

        // Shape-dependent forbidden-even-null checks need isAllDay / locationType first.
        if (!TryGetRequiredBool(root, "isAllDay", out var isAllDay, out error) ||
            !TryGetRequiredString(root, "locationType", out var locationType, out error) ||
            !TryGetRequiredString(root, "title", out var title, out error))
        {
            return false;
        }

        if (string.Equals(entryType, CalendarEntryTypes.Project, StringComparison.Ordinal) && !isAllDay)
        {
            error = "Project entries must set isAllDay to true.";
            return false;
        }

        if (isAllDay)
        {
            if (seen.Contains("startsAt") || seen.Contains("endsAt") || seen.Contains("timeZoneId"))
            {
                error = "startsAt, endsAt, and timeZoneId are forbidden for all-day entries.";
                return false;
            }
        }
        else
        {
            if (seen.Contains("startDate") || seen.Contains("endDate"))
            {
                error = "startDate and endDate are forbidden for timed entries.";
                return false;
            }
        }

        if (!TryValidateLocationPropertyPresence(seen, locationType, out error))
        {
            return false;
        }

        string? description = null;
        if (seen.Contains("description"))
        {
            if (!TryGetOptionalString(root, "description", out description, out error))
            {
                return false;
            }
        }

        DateOnly? startDate = null;
        DateOnly? endDate = null;
        DateTimeOffset? startsAt = null;
        DateTimeOffset? endsAt = null;
        string? timeZoneId = null;

        if (isAllDay || string.Equals(entryType, CalendarEntryTypes.Project, StringComparison.Ordinal))
        {
            if (!TryGetRequiredDateOnly(root, "startDate", out var parsedStart, out error) ||
                !TryGetRequiredDateOnly(root, "endDate", out var parsedEnd, out error))
            {
                return false;
            }

            startDate = parsedStart;
            endDate = parsedEnd;
        }
        else
        {
            if (!TryGetRequiredInstant(root, "startsAt", out var parsedStarts, out error) ||
                !TryGetRequiredInstant(root, "endsAt", out var parsedEnds, out error) ||
                !TryGetRequiredString(root, "timeZoneId", out timeZoneId, out error))
            {
                return false;
            }

            startsAt = parsedStarts;
            endsAt = parsedEnds;
        }

        string? locationText = null;
        string? onlineMeetingUrl = null;
        if (seen.Contains("locationText"))
        {
            if (!TryGetOptionalString(root, "locationText", out locationText, out error))
            {
                return false;
            }
        }

        if (seen.Contains("onlineMeetingUrl"))
        {
            if (!TryGetOptionalString(root, "onlineMeetingUrl", out var rawUrl, out error))
            {
                return false;
            }

            if (!CalendarFieldNormalization.TryCanonicalizeHttpsAbsoluteUri(rawUrl, out onlineMeetingUrl, out var urlError))
            {
                error = urlError ?? "onlineMeetingUrl is invalid.";
                return false;
            }
        }

        Guid? departmentId = null;
        if (seen.Contains("departmentId"))
        {
            if (!TryGetRequiredGuid(root, "departmentId", out var parsedDepartmentId, out error))
            {
                return false;
            }

            departmentId = parsedDepartmentId;
        }

        string? projectScope = null;
        if (seen.Contains("projectScope"))
        {
            if (!TryGetRequiredString(root, "projectScope", out projectScope, out error))
            {
                return false;
            }
        }

        if (string.Equals(entryType, CalendarEntryTypes.Project, StringComparison.Ordinal))
        {
            if (projectScope is null || !CalendarProjectScopes.All.Contains(projectScope))
            {
                error = "projectScope is invalid.";
                return false;
            }

            if (string.Equals(projectScope, CalendarProjectScopes.Department, StringComparison.Ordinal) &&
                !seen.Contains("departmentId"))
            {
                error = "departmentId is required.";
                return false;
            }

            if (string.Equals(projectScope, CalendarProjectScopes.CompanyWide, StringComparison.Ordinal) &&
                seen.Contains("departmentId"))
            {
                error = "departmentId is forbidden for CompanyWide Project.";
                return false;
            }
        }

        string? clientNameSnapshot = null;
        if (seen.Contains("clientNameSnapshot"))
        {
            if (!TryGetRequiredString(root, "clientNameSnapshot", out clientNameSnapshot, out error))
            {
                return false;
            }
        }

        IReadOnlyList<CalendarInternalParticipantCreateItem>? internals = null;
        if (seen.Contains("internalParticipants"))
        {
            if (!TryParseInternalCreateArray(root.GetProperty("internalParticipants"), out internals, out error))
            {
                return false;
            }
        }

        IReadOnlyList<CalendarExternalParticipantCreateItem>? externals = null;
        if (seen.Contains("externalParticipants"))
        {
            if (!TryParseExternalCreateArray(root.GetProperty("externalParticipants"), out externals, out error))
            {
                return false;
            }
        }

        document = new CalendarCreateDocument
        {
            EntryType = entryType,
            Title = title,
            Description = description,
            IsAllDay = isAllDay,
            StartDate = startDate,
            EndDate = endDate,
            StartsAt = startsAt,
            EndsAt = endsAt,
            TimeZoneId = timeZoneId,
            LocationType = locationType,
            LocationText = locationText,
            OnlineMeetingUrl = onlineMeetingUrl,
            DepartmentId = departmentId,
            ProjectScope = projectScope,
            ClientNameSnapshot = clientNameSnapshot,
            InternalParticipants = internals,
            ExternalParticipants = externals,
        };
        return true;
    }

    private static bool TryValidateLocationPropertyPresence(
        HashSet<string> seen,
        string locationType,
        out string error)
    {
        error = string.Empty;
        switch (locationType)
        {
            case CalendarLocationTypes.Physical:
                if (!seen.Contains("locationText"))
                {
                    error = "locationText is required for Physical locationType.";
                    return false;
                }

                if (seen.Contains("onlineMeetingUrl"))
                {
                    error = "onlineMeetingUrl is forbidden for Physical locationType.";
                    return false;
                }

                return true;

            case CalendarLocationTypes.Online:
                if (!seen.Contains("onlineMeetingUrl"))
                {
                    error = "onlineMeetingUrl is required for Online locationType.";
                    return false;
                }

                if (seen.Contains("locationText"))
                {
                    error = "locationText is forbidden for Online locationType.";
                    return false;
                }

                return true;

            case CalendarLocationTypes.Hybrid:
                if (!seen.Contains("locationText") || !seen.Contains("onlineMeetingUrl"))
                {
                    error = "locationText and onlineMeetingUrl are required for Hybrid locationType.";
                    return false;
                }

                return true;

            case CalendarLocationTypes.Unspecified:
                if (seen.Contains("locationText") || seen.Contains("onlineMeetingUrl"))
                {
                    error = "locationText and onlineMeetingUrl are forbidden for Unspecified locationType.";
                    return false;
                }

                return true;

            default:
                error = "locationType is invalid.";
                return false;
        }
    }

    private static bool TryParseInternalCreateArray(
        JsonElement value,
        out IReadOnlyList<CalendarInternalParticipantCreateItem> items,
        out string error)
    {
        items = Array.Empty<CalendarInternalParticipantCreateItem>();
        error = string.Empty;
        if (value.ValueKind != JsonValueKind.Array)
        {
            error = "internalParticipants must be an array.";
            return false;
        }

        var list = new List<CalendarInternalParticipantCreateItem>();
        foreach (var element in value.EnumerateArray())
        {
            if (element.ValueKind != JsonValueKind.Object)
            {
                error = "internalParticipants items must be objects.";
                return false;
            }

            if (!CalendarJsonStrictObjectParser.TryValidateObject(
                    element,
                    CalendarJsonPropertyAllowlists.InternalParticipantObject,
                    "internalParticipants",
                    out var itemSeen,
                    out error))
            {
                return false;
            }

            if (!itemSeen.Contains("employeeId") || !itemSeen.Contains("participantRole"))
            {
                error = "internalParticipants items must include employeeId and participantRole.";
                return false;
            }

            if (!TryGetRequiredGuid(element, "employeeId", out var employeeId, out error) ||
                !TryGetRequiredString(element, "participantRole", out var role, out error))
            {
                return false;
            }

            list.Add(new CalendarInternalParticipantCreateItem(employeeId, role));
        }

        items = list;
        return true;
    }

    private static bool TryParseExternalCreateArray(
        JsonElement value,
        out IReadOnlyList<CalendarExternalParticipantCreateItem> items,
        out string error)
    {
        items = Array.Empty<CalendarExternalParticipantCreateItem>();
        error = string.Empty;
        if (value.ValueKind != JsonValueKind.Array)
        {
            error = "externalParticipants must be an array.";
            return false;
        }

        var list = new List<CalendarExternalParticipantCreateItem>();
        foreach (var element in value.EnumerateArray())
        {
            if (!CalendarJsonStrictObjectParser.TryValidateObject(
                    element,
                    CalendarJsonPropertyAllowlists.ExternalParticipantCreateObject,
                    "externalParticipants",
                    out var itemSeen,
                    out error))
            {
                return false;
            }

            if (!itemSeen.Contains("displayName"))
            {
                error = "displayName is required.";
                return false;
            }

            if (!TryGetRequiredString(element, "displayName", out var displayName, out error))
            {
                return false;
            }

            string? organizationName = null;
            if (itemSeen.Contains("organizationName"))
            {
                if (!TryReadNullableString(
                        element.GetProperty("organizationName"),
                        "organizationName",
                        out organizationName,
                        out error))
                {
                    return false;
                }
            }

            string? email = null;
            if (itemSeen.Contains("email"))
            {
                if (!TryReadNullableString(element.GetProperty("email"), "email", out email, out error))
                {
                    return false;
                }
            }

            list.Add(new CalendarExternalParticipantCreateItem(displayName, organizationName, email));
        }

        items = list;
        return true;
    }

    internal static bool TryGetRequiredString(JsonElement root, string name, out string value, out string error)
    {
        value = string.Empty;
        error = string.Empty;
        if (!root.TryGetProperty(name, out var property) || property.ValueKind != JsonValueKind.String)
        {
            error = $"{name} must be a string.";
            return false;
        }

        value = property.GetString()!;
        return true;
    }

    internal static bool TryGetOptionalString(JsonElement root, string name, out string? value, out string error)
    {
        value = null;
        error = string.Empty;
        var property = root.GetProperty(name);
        return TryReadNullableString(property, name, out value, out error);
    }

    internal static bool TryReadNullableString(JsonElement property, string name, out string? value, out string error)
    {
        value = null;
        error = string.Empty;
        if (property.ValueKind == JsonValueKind.Null)
        {
            return true;
        }

        if (property.ValueKind != JsonValueKind.String)
        {
            error = $"{name} must be a string or null.";
            return false;
        }

        value = property.GetString();
        return true;
    }

    internal static bool TryGetRequiredBool(JsonElement root, string name, out bool value, out string error)
    {
        value = false;
        error = string.Empty;
        if (!root.TryGetProperty(name, out var property) ||
            property.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
        {
            error = $"{name} must be a boolean.";
            return false;
        }

        value = property.GetBoolean();
        return true;
    }

    internal static bool TryGetRequiredGuid(JsonElement root, string name, out Guid value, out string error)
    {
        value = Guid.Empty;
        error = string.Empty;
        if (!root.TryGetProperty(name, out var property) ||
            property.ValueKind != JsonValueKind.String ||
            !Guid.TryParse(property.GetString(), out value) ||
            value == Guid.Empty)
        {
            error = $"{name} must be a nonempty UUID.";
            return false;
        }

        return true;
    }

    internal static bool TryGetRequiredDateOnly(JsonElement root, string name, out DateOnly value, out string error)
    {
        value = default;
        error = string.Empty;
        if (!root.TryGetProperty(name, out var property) || property.ValueKind != JsonValueKind.String)
        {
            error = $"{name} must be an ISO date string (yyyy-MM-dd).";
            return false;
        }

        if (!DateOnly.TryParseExact(
                property.GetString(),
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out value))
        {
            error = $"{name} must be an ISO date string (yyyy-MM-dd).";
            return false;
        }

        return true;
    }

    internal static bool TryGetRequiredInstant(JsonElement root, string name, out DateTimeOffset value, out string error)
    {
        value = default;
        error = string.Empty;
        if (!root.TryGetProperty(name, out var property) || property.ValueKind != JsonValueKind.String)
        {
            error = $"{name} must be an RFC 3339 timestamp string.";
            return false;
        }

        if (!CalendarFieldNormalization.TryParseRfc3339UtcInstant(property.GetString(), name, out value, out var parseError))
        {
            error = parseError!;
            return false;
        }

        return true;
    }
}
