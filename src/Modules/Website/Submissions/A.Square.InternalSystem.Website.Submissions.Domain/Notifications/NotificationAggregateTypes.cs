namespace A.Square.InternalSystem.Website.Submissions.Domain;

public static class NotificationAggregateTypes
{
    public const string CareerApplication = "CareerApplication";
    public const string ServiceRequest = "ServiceRequest";
    public const string MeetingBooking = "MeetingBooking";

    public static readonly IReadOnlyList<string> All =
    [
        CareerApplication,
        ServiceRequest,
        MeetingBooking,
    ];
}
