namespace A.Square.InternalSystem.TaskManagement.Domain;

public static class TaskAssignmentStatuses
{
    public const string PendingAcceptance = "PendingAcceptance";
    public const string Accepted = "Accepted";
    public const string InProgress = "InProgress";
    public const string Completed = "Completed";
    public const string Rejected = "Rejected";
    public const string Withdrawn = "Withdrawn";
    public const string Replaced = "Replaced";

    public static readonly HashSet<string> All = new(StringComparer.Ordinal)
    {
        PendingAcceptance,
        Accepted,
        InProgress,
        Completed,
        Rejected,
        Withdrawn,
        Replaced,
    };

    public static readonly HashSet<string> Unresolved = new(StringComparer.Ordinal)
    {
        PendingAcceptance,
        Accepted,
        InProgress,
        Rejected,
    };

    public static readonly HashSet<string> Terminal = new(StringComparer.Ordinal)
    {
        Completed,
        Withdrawn,
        Replaced,
    };

    public static bool IsActive(string status) =>
        !string.Equals(status, Withdrawn, StringComparison.Ordinal) &&
        !string.Equals(status, Replaced, StringComparison.Ordinal);

    public static bool IsUnresolved(string status) => Unresolved.Contains(status);

    public static bool IsTerminal(string status) => Terminal.Contains(status);
}
