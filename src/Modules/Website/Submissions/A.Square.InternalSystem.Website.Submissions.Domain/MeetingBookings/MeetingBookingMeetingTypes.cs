namespace A.Square.InternalSystem.Website.Submissions.Domain;

public static class MeetingBookingMeetingTypes
{
    public const string General = "general";
    public const string Project = "project";
    public const string Partnership = "partnership";

    public static readonly IReadOnlyList<string> All =
    [
        General,
        Project,
        Partnership,
    ];
}
