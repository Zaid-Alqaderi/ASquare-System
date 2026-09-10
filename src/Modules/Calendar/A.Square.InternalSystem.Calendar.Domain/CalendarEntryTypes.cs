namespace A.Square.InternalSystem.Calendar.Domain;

public static class CalendarEntryTypes
{
    public const string DepartmentMeeting = "DepartmentMeeting";
    public const string EventDate = "EventDate";
    public const string Project = "Project";
    public const string ClientMeeting = "ClientMeeting";
    public const string OnSiteMeeting = "OnSiteMeeting";

    public static readonly HashSet<string> All = new(StringComparer.Ordinal)
    {
        DepartmentMeeting,
        EventDate,
        Project,
        ClientMeeting,
        OnSiteMeeting,
    };
}

public static class CalendarEntryStatuses
{
    public const string Scheduled = "Scheduled";
    public const string Cancelled = "Cancelled";
    public const string Archived = "Archived";

    public static readonly HashSet<string> All = new(StringComparer.Ordinal)
    {
        Scheduled,
        Cancelled,
        Archived,
    };
}

public static class CalendarLocationTypes
{
    public const string Physical = "Physical";
    public const string Online = "Online";
    public const string Hybrid = "Hybrid";
    public const string Unspecified = "Unspecified";

    public static readonly HashSet<string> All = new(StringComparer.Ordinal)
    {
        Physical,
        Online,
        Hybrid,
        Unspecified,
    };
}

public static class CalendarProjectScopes
{
    public const string Department = "Department";
    public const string CompanyWide = "CompanyWide";

    public static readonly HashSet<string> All = new(StringComparer.Ordinal)
    {
        Department,
        CompanyWide,
    };
}

public static class CalendarParticipantRoles
{
    public const string Organizer = "Organizer";
    public const string Attendee = "Attendee";

    public static readonly HashSet<string> All = new(StringComparer.Ordinal)
    {
        Organizer,
        Attendee,
    };
}
