using A.Square.InternalSystem.Calendar.Domain;

namespace A.Square.InternalSystem.Calendar.Application;

/// <summary>
/// Pure JSON property-name allowlists for Calendar create/patch bodies (Api parsers).
/// Duplicate/unknown names are rejected by the Api layer using these sets.
/// </summary>
public static class CalendarJsonPropertyAllowlists
{
    public static readonly HashSet<string> CommonCreateRequired = new(StringComparer.Ordinal)
    {
        "entryType",
        "title",
        "isAllDay",
        "locationType",
    };

    public static readonly HashSet<string> AlwaysMutablePatch = new(StringComparer.Ordinal)
    {
        "title",
        "description",
    };

    public static readonly HashSet<string> LifecycleBody = new(StringComparer.Ordinal)
    {
        "rowVersion",
    };

    public static readonly HashSet<string> ParticipantsPutBody = new(StringComparer.Ordinal)
    {
        "rowVersion",
        "internalParticipants",
        "externalParticipants",
    };

    public static readonly HashSet<string> InternalParticipantObject = new(StringComparer.Ordinal)
    {
        "employeeId",
        "participantRole",
    };

    public static readonly HashSet<string> ExternalParticipantCreateObject = new(StringComparer.Ordinal)
    {
        "displayName",
        "organizationName",
        "email",
    };

    public static readonly HashSet<string> ExternalParticipantPutObject = new(StringComparer.Ordinal)
    {
        "externalParticipantId",
        "displayName",
        "organizationName",
        "email",
    };

    public static readonly HashSet<string> AlwaysImmutablePatch = new(StringComparer.Ordinal)
    {
        "entryType",
        "projectScope",
        "departmentId",
        "createdByEmployeeId",
        "status",
        "cancelledByEmployeeId",
        "cancelledAt",
        "archivedByEmployeeId",
        "archivedAt",
        "internalParticipants",
        "externalParticipants",
        "createdAt",
        "updatedAt",
        "id",
    };

    public static HashSet<string> CreateAllowedProperties(string entryType)
    {
        var allowed = new HashSet<string>(StringComparer.Ordinal)
        {
            "entryType",
            "title",
            "description",
            "isAllDay",
            "locationType",
        };

        switch (entryType)
        {
            case CalendarEntryTypes.DepartmentMeeting:
                allowed.Add("departmentId");
                allowed.Add("internalParticipants");
                AddTimeAndLocationCreateProperties(allowed, includeTimed: true);
                break;

            case CalendarEntryTypes.EventDate:
                allowed.Add("internalParticipants");
                AddTimeAndLocationCreateProperties(allowed, includeTimed: true);
                break;

            case CalendarEntryTypes.Project:
                allowed.Add("projectScope");
                allowed.Add("departmentId");
                allowed.Add("startDate");
                allowed.Add("endDate");
                break;

            case CalendarEntryTypes.ClientMeeting:
                allowed.Add("clientNameSnapshot");
                allowed.Add("internalParticipants");
                allowed.Add("externalParticipants");
                AddTimeAndLocationCreateProperties(allowed, includeTimed: true);
                break;

            case CalendarEntryTypes.OnSiteMeeting:
                allowed.Add("internalParticipants");
                AddTimeAndLocationCreateProperties(allowed, includeTimed: true);
                break;
        }

        return allowed;
    }

    public static HashSet<string> PatchAllowedProperties(string entryType)
    {
        var allowed = new HashSet<string>(StringComparer.Ordinal)
        {
            "rowVersion",
            "title",
            "description",
        };

        switch (entryType)
        {
            case CalendarEntryTypes.Project:
                allowed.Add("startDate");
                allowed.Add("endDate");
                break;

            case CalendarEntryTypes.ClientMeeting:
                allowed.Add("clientNameSnapshot");
                AddNonProjectPatchTimeAndLocation(allowed);
                break;

            case CalendarEntryTypes.DepartmentMeeting:
            case CalendarEntryTypes.EventDate:
            case CalendarEntryTypes.OnSiteMeeting:
                AddNonProjectPatchTimeAndLocation(allowed);
                break;
        }

        return allowed;
    }

    /// <summary>
    /// Properties forbidden on create for the entry type even when JSON null.
    /// </summary>
    public static HashSet<string> CreateForbiddenProperties(string entryType) =>
        entryType switch
        {
            CalendarEntryTypes.DepartmentMeeting => new(StringComparer.Ordinal)
            {
                "projectScope",
                "clientNameSnapshot",
                "externalParticipants",
            },
            CalendarEntryTypes.EventDate => new(StringComparer.Ordinal)
            {
                "departmentId",
                "projectScope",
                "clientNameSnapshot",
                "externalParticipants",
            },
            CalendarEntryTypes.Project => new(StringComparer.Ordinal)
            {
                "clientNameSnapshot",
                "internalParticipants",
                "externalParticipants",
                "startsAt",
                "endsAt",
                "timeZoneId",
                "locationText",
                "onlineMeetingUrl",
            },
            CalendarEntryTypes.ClientMeeting => new(StringComparer.Ordinal)
            {
                "departmentId",
                "projectScope",
            },
            CalendarEntryTypes.OnSiteMeeting => new(StringComparer.Ordinal)
            {
                "departmentId",
                "projectScope",
                "clientNameSnapshot",
                "externalParticipants",
            },
            _ => new(StringComparer.Ordinal),
        };

    private static void AddTimeAndLocationCreateProperties(HashSet<string> allowed, bool includeTimed)
    {
        allowed.Add("startDate");
        allowed.Add("endDate");
        if (includeTimed)
        {
            allowed.Add("startsAt");
            allowed.Add("endsAt");
            allowed.Add("timeZoneId");
        }

        allowed.Add("locationText");
        allowed.Add("onlineMeetingUrl");
    }

    private static void AddNonProjectPatchTimeAndLocation(HashSet<string> allowed)
    {
        allowed.Add("isAllDay");
        allowed.Add("startDate");
        allowed.Add("endDate");
        allowed.Add("startsAt");
        allowed.Add("endsAt");
        allowed.Add("timeZoneId");
        allowed.Add("locationType");
        allowed.Add("locationText");
        allowed.Add("onlineMeetingUrl");
    }
}
