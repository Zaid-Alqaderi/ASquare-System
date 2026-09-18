namespace A.Square.InternalSystem.Website.Submissions.Domain;

public static class MeetingBookingMeetingTypes
{
    public const string General = "general";
    public const string Project = "project";
    public const string Partnership = "partnership";
    public const string Service = "service";

    /// <summary>
    /// Codes accepted by the public standalone meeting-booking API.
    /// </summary>
    public static readonly IReadOnlyList<string> PublicCodes =
    [
        General,
        Project,
        Partnership,
    ];

    public static readonly IReadOnlyList<string> All =
    [
        General,
        Project,
        Partnership,
        Service,
    ];
}
