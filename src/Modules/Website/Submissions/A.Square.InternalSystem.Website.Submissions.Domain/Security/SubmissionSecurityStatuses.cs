namespace A.Square.InternalSystem.Website.Submissions.Domain;

public static class SubmissionSecurityStatuses
{
    public const string PendingScan = "PendingScan";
    public const string Clean = "Clean";
    public const string SecurityRejected = "SecurityRejected";
    public const string ScanFailed = "ScanFailed";

    public static readonly IReadOnlyList<string> All =
    [
        PendingScan,
        Clean,
        SecurityRejected,
        ScanFailed,
    ];
}
