namespace A.Square.InternalSystem.Website.Submissions.Domain;

public static class CareerApplicationBusinessStatuses
{
    public const string Submitted = "Submitted";
    public const string UnderReview = "UnderReview";
    public const string Shortlisted = "Shortlisted";
    public const string Accepted = "Accepted";
    public const string Rejected = "Rejected";

    public static readonly IReadOnlyList<string> All =
    [
        Submitted,
        UnderReview,
        Shortlisted,
        Accepted,
        Rejected,
    ];
}
