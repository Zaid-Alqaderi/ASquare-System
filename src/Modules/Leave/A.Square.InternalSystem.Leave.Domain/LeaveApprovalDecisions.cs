namespace A.Square.InternalSystem.Leave.Domain;

public static class LeaveApprovalDecisions
{
    public const string Pending = "Pending";
    public const string Approved = "Approved";
    public const string Rejected = "Rejected";
    public const string ChangesRequested = "ChangesRequested";

    /// <summary>A later stage that never ran because an earlier stage rejected the request.</summary>
    public const string Skipped = "Skipped";

    public static readonly HashSet<string> All = new(StringComparer.Ordinal)
    {
        Pending,
        Approved,
        Rejected,
        ChangesRequested,
        Skipped,
    };
}
