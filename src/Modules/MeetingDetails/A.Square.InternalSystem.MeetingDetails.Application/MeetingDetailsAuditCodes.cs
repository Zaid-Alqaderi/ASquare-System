namespace A.Square.InternalSystem.MeetingDetails.Application;

public static class MeetingDetailsAuditCodes
{
    public const string ModuleCode = "MeetingDetails";
    public const string ResourceType = "MeetingDetails";
    public const int SnapshotSchemaVersion = 1;

    public const string MeetingDetailsCreated = "MeetingDetailsCreated";
    public const string MeetingDetailsUpdated = "MeetingDetailsUpdated";
    public const string MeetingDetailsManageDenied = "MeetingDetailsManageDenied";
}

public static class MeetingDetailsAuditChangedFields
{
    public const string Summary = "summary";
    public const string AdditionalNotes = "additional_notes";
    public const string DiscussionPoints = "discussion_points";
    public const string Decisions = "decisions";
    public const string ActionItems = "action_items";

    public static readonly HashSet<string> Allowed = new(StringComparer.Ordinal)
    {
        Summary,
        AdditionalNotes,
        DiscussionPoints,
        Decisions,
        ActionItems,
    };
}
