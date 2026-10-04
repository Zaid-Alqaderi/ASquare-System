using System.Text.Json;
using A.Square.InternalSystem.Calendar.Application;
using A.Square.InternalSystem.Calendar.Domain;

namespace A.Square.InternalSystem.Calendar.Api;

internal static class CalendarParticipantsPutJsonParser
{
    public static bool TryParse(
        JsonElement root,
        out CalendarParticipantsPutDocument? document,
        out string error)
    {
        document = null;
        error = string.Empty;

        if (root.ValueKind != JsonValueKind.Object)
        {
            error = "PUT participants body must be a JSON object.";
            return false;
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        Guid? rowVersion = null;
        IReadOnlyList<CalendarInternalParticipantPutItem>? internals = null;
        IReadOnlyList<CalendarExternalParticipantPutItem>? externals = null;

        foreach (var property in root.EnumerateObject())
        {
            if (!seen.Add(property.Name))
            {
                error = $"Duplicate property '{property.Name}' is not allowed.";
                return false;
            }

            if (!CalendarJsonPropertyAllowlists.ParticipantsPutBody.Contains(property.Name))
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

                case "internalParticipants":
                    if (!TryParseInternals(property.Value, out internals, out error))
                    {
                        return false;
                    }

                    break;

                case "externalParticipants":
                    if (!TryParseExternals(property.Value, out externals, out error))
                    {
                        return false;
                    }

                    break;
            }
        }

        if (rowVersion is null || internals is null || externals is null)
        {
            error = "rowVersion, internalParticipants, and externalParticipants are required.";
            return false;
        }

        document = new CalendarParticipantsPutDocument
        {
            RowVersion = rowVersion.Value,
            InternalParticipants = internals,
            ExternalParticipants = externals,
        };
        return true;
    }

    private static bool TryParseInternals(
        JsonElement value,
        out IReadOnlyList<CalendarInternalParticipantPutItem> items,
        out string error)
    {
        items = Array.Empty<CalendarInternalParticipantPutItem>();
        error = string.Empty;
        if (value.ValueKind != JsonValueKind.Array)
        {
            error = "internalParticipants must be an array.";
            return false;
        }

        var list = new List<CalendarInternalParticipantPutItem>();
        foreach (var element in value.EnumerateArray())
        {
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

            if (!CalendarCreateJsonParser.TryGetRequiredGuid(element, "employeeId", out var employeeId, out error) ||
                !CalendarCreateJsonParser.TryGetRequiredString(element, "participantRole", out var role, out error))
            {
                return false;
            }

            list.Add(new CalendarInternalParticipantPutItem(employeeId, role));
        }

        items = list;
        return true;
    }

    private static bool TryParseExternals(
        JsonElement value,
        out IReadOnlyList<CalendarExternalParticipantPutItem> items,
        out string error)
    {
        items = Array.Empty<CalendarExternalParticipantPutItem>();
        error = string.Empty;
        if (value.ValueKind != JsonValueKind.Array)
        {
            error = "externalParticipants must be an array.";
            return false;
        }

        var list = new List<CalendarExternalParticipantPutItem>();
        foreach (var element in value.EnumerateArray())
        {
            if (!CalendarJsonStrictObjectParser.TryValidateObject(
                    element,
                    CalendarJsonPropertyAllowlists.ExternalParticipantPutObject,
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

            Guid? externalId = null;
            if (itemSeen.Contains("externalParticipantId"))
            {
                var idElement = element.GetProperty("externalParticipantId");
                if (idElement.ValueKind == JsonValueKind.Null)
                {
                    externalId = null;
                }
                else if (idElement.ValueKind != JsonValueKind.String ||
                         !Guid.TryParse(idElement.GetString(), out var parsed) ||
                         parsed == Guid.Empty)
                {
                    error = "externalParticipantId must be a nonempty UUID or null.";
                    return false;
                }
                else
                {
                    externalId = parsed;
                }
            }

            if (!CalendarCreateJsonParser.TryGetRequiredString(element, "displayName", out var displayName, out error))
            {
                return false;
            }

            string? organizationName = null;
            if (itemSeen.Contains("organizationName") &&
                !CalendarCreateJsonParser.TryReadNullableString(
                    element.GetProperty("organizationName"),
                    "organizationName",
                    out organizationName,
                    out error))
            {
                return false;
            }

            string? email = null;
            if (itemSeen.Contains("email") &&
                !CalendarCreateJsonParser.TryReadNullableString(
                    element.GetProperty("email"),
                    "email",
                    out email,
                    out error))
            {
                return false;
            }

            list.Add(new CalendarExternalParticipantPutItem(externalId, displayName, organizationName, email));
        }

        items = list;
        return true;
    }
}

internal static class CalendarLifecycleJsonParser
{
    public static bool TryParseRowVersion(JsonElement root, out Guid rowVersion, out string error)
    {
        rowVersion = Guid.Empty;
        error = string.Empty;

        if (root.ValueKind != JsonValueKind.Object)
        {
            error = "Lifecycle body must be a JSON object.";
            return false;
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        Guid? parsed = null;
        foreach (var property in root.EnumerateObject())
        {
            if (!seen.Add(property.Name))
            {
                error = $"Duplicate property '{property.Name}' is not allowed.";
                return false;
            }

            if (!CalendarJsonPropertyAllowlists.LifecycleBody.Contains(property.Name))
            {
                error = $"Unknown or forbidden property '{property.Name}'.";
                return false;
            }

            if (property.Value.ValueKind != JsonValueKind.String ||
                !Guid.TryParse(property.Value.GetString(), out var value) ||
                value == Guid.Empty)
            {
                error = "rowVersion must be a nonempty UUID.";
                return false;
            }

            parsed = value;
        }

        if (parsed is null)
        {
            error = "rowVersion is required.";
            return false;
        }

        rowVersion = parsed.Value;
        return true;
    }
}
