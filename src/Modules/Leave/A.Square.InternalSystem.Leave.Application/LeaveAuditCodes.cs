namespace A.Square.InternalSystem.Leave.Application;

public static class LeaveAuditCodes
{
    public const string ModuleCode = "Leave";
    public const string ResourceType = "LeaveRequest";
    public const int SnapshotSchemaVersion = 1;

    public const string LeaveCreated = "LeaveCreated";
    public const string LeaveDecided = "LeaveDecided";
    public const string LeaveResubmitted = "LeaveResubmitted";
    public const string LeaveCancelled = "LeaveCancelled";
    public const string LeaveCreateDenied = "LeaveCreateDenied";
    public const string LeaveDecideDenied = "LeaveDecideDenied";
}
