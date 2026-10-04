namespace A.Square.InternalSystem.TaskManagement.Domain;

public static class TaskWorkflowStatuses
{
    public const string PendingAcceptance = "PendingAcceptance";
    public const string Accepted = "Accepted";
    public const string InProgress = "InProgress";
    public const string Completed = "Completed";
    public const string Rejected = "Rejected";
    public const string Cancelled = "Cancelled";

    public static readonly HashSet<string> All = new(StringComparer.Ordinal)
    {
        PendingAcceptance,
        Accepted,
        InProgress,
        Completed,
        Rejected,
        Cancelled,
    };
}
