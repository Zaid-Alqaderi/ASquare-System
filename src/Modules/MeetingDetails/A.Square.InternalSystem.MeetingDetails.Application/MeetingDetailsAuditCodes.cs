namespace A.Square.InternalSystem.MeetingDetails.Application;

public static class MeetingDetailsAuditCodes
{
    public const string ModuleCode = "MeetingDetails";
    public const string ResourceType = "MeetingDetails";
    public const int SnapshotSchemaVersion = 2;

    public const string MeetingDetailsItemAdded = "MeetingDetailsItemAdded";
    public const string MeetingDetailsManageDenied = "MeetingDetailsManageDenied";
}

public static class MeetingDetailsItemKinds
{
    public const string Note = "Note";
    public const string DiscussionPoint = "DiscussionPoint";
    public const string Decision = "Decision";
    public const string ActionItem = "ActionItem";
}
