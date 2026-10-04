namespace A.Square.InternalSystem.TaskManagement.Domain;

public static class TaskTimelineStatuses
{
    public const string OnTrack = "OnTrack";
    public const string Overdue = "Overdue";
    public const string CompletedOnTime = "CompletedOnTime";
    public const string CompletedLate = "CompletedLate";

    public static readonly HashSet<string> All = new(StringComparer.Ordinal)
    {
        OnTrack,
        Overdue,
        CompletedOnTime,
        CompletedLate,
    };
}
