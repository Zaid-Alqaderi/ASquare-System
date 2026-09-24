namespace A.Square.InternalSystem.Website.Submissions.Domain;

public static class MeetingBookingBusinessStatuses
{
    public const string Submitted = "Submitted";
    public const string Confirmed = "Confirmed";
    public const string Rescheduled = "Rescheduled";
    public const string Cancelled = "Cancelled";
    public const string Completed = "Completed";

    public static readonly IReadOnlyList<string> All =
    [
        Submitted,
        Confirmed,
        Rescheduled,
        Cancelled,
        Completed,
    ];
}
