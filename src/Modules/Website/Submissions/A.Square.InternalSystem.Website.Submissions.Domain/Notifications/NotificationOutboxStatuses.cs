namespace A.Square.InternalSystem.Website.Submissions.Domain;

public static class NotificationOutboxStatuses
{
    public const string Pending = "Pending";
    public const string Processing = "Processing";
    public const string Sent = "Sent";
    public const string Failed = "Failed";
    public const string DeadLetter = "DeadLetter";

    public static readonly IReadOnlyList<string> All =
    [
        Pending,
        Processing,
        Sent,
        Failed,
        DeadLetter,
    ];
}
