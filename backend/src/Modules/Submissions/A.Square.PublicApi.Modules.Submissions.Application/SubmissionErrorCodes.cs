namespace A.Square.PublicApi.Modules.Submissions.Application;

public static class SubmissionErrorCodes
{
    public const string Validation = "ASQ-VALIDATION";
    public const string NotFound = "ASQ-NOT-FOUND";
    public const string SelectionStale = "ASQ-SELECTION-STALE";
    public const string OpportunityClosed = "ASQ-OPPORTUNITY-CLOSED";
    public const string IdempotencyConflict = "ASQ-IDEMPOTENCY-CONFLICT";
    public const string FileTooLarge = "ASQ-FILE-TOO-LARGE";
    public const string FileType = "ASQ-FILE-TYPE";
    public const string RateLimited = "ASQ-RATE-LIMITED";
    public const string Unexpected = "ASQ-UNEXPECTED";
    public const string DependencyUnavailable = "ASQ-DEPENDENCY-UNAVAILABLE";
}
