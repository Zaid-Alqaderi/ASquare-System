namespace A.Square.InternalSystem.Website.Submissions.Domain;

public static class ServiceRequestBusinessStatuses
{
    public const string Submitted = "Submitted";
    public const string Assigned = "Assigned";
    public const string InReview = "InReview";
    public const string NeedsInformation = "NeedsInformation";
    public const string Accepted = "Accepted";
    public const string Rejected = "Rejected";
    public const string Closed = "Closed";

    public static readonly IReadOnlyList<string> All =
    [
        Submitted,
        Assigned,
        InReview,
        NeedsInformation,
        Accepted,
        Rejected,
        Closed,
    ];
}
