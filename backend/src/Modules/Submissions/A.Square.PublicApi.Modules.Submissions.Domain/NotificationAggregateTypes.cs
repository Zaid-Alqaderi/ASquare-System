namespace A.Square.PublicApi.Modules.Submissions.Domain;

public static class NotificationAggregateTypes
{
    public const string CareerApplication = "CareerApplication";
    public const string ServiceRequest = "ServiceRequest";

    public static readonly IReadOnlyList<string> All =
    [
        CareerApplication,
        ServiceRequest,
    ];
}
