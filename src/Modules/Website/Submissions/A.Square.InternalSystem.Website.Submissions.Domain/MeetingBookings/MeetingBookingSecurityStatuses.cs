namespace A.Square.InternalSystem.Website.Submissions.Domain;

public static class MeetingBookingSecurityStatuses
{
    public const string PendingScan = SubmissionSecurityStatuses.PendingScan;
    public const string Clean = SubmissionSecurityStatuses.Clean;
    public const string SecurityRejected = SubmissionSecurityStatuses.SecurityRejected;
    public const string ScanFailed = SubmissionSecurityStatuses.ScanFailed;

    public static readonly IReadOnlyList<string> All = SubmissionSecurityStatuses.All;
}
