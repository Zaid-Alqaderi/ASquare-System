namespace A.Square.InternalSystem.Leave.Domain;

public static class LeaveRequestStatuses
{
    public const string PendingHod = "PendingHod";
    public const string PendingAdministration = "PendingAdministration";
    public const string PendingCeo = "PendingCeo";
    public const string Approved = "Approved";
    public const string Rejected = "Rejected";
    public const string ChangesRequested = "ChangesRequested";
    public const string Cancelled = "Cancelled";

    public static readonly HashSet<string> All = new(StringComparer.Ordinal)
    {
        PendingHod,
        PendingAdministration,
        PendingCeo,
        Approved,
        Rejected,
        ChangesRequested,
        Cancelled,
    };

    public static readonly HashSet<string> OpenStatuses = new(StringComparer.Ordinal)
    {
        PendingHod,
        PendingAdministration,
        PendingCeo,
        ChangesRequested,
    };

    public static string PendingStatusFor(string stage) => stage switch
    {
        LeaveApprovalStages.Hod => PendingHod,
        LeaveApprovalStages.Administration => PendingAdministration,
        LeaveApprovalStages.Ceo => PendingCeo,
        _ => throw new ArgumentOutOfRangeException(nameof(stage), stage, "Unknown approval stage."),
    };
}
