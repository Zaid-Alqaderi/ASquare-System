namespace A.Square.PublicApi.Modules.Submissions.Application;

public sealed class SubmissionException : Exception
{
    public SubmissionException(SubmissionFailureKind kind, string errorCode, string title)
        : base(title)
    {
        Kind = kind;
        ErrorCode = errorCode;
        Title = title;
    }

    public SubmissionFailureKind Kind { get; }

    public string ErrorCode { get; }

    public string Title { get; }

    public int? RetryAfterSeconds { get; init; }

    public static SubmissionException Validation(string title) =>
        new(SubmissionFailureKind.Validation, SubmissionErrorCodes.Validation, title);

    public static SubmissionException FileTooLarge() =>
        new(
            SubmissionFailureKind.FileTooLarge,
            SubmissionErrorCodes.FileTooLarge,
            "The upload exceeds the allowed size.");

    public static SubmissionException FileType() =>
        new(
            SubmissionFailureKind.FileType,
            SubmissionErrorCodes.FileType,
            "The upload is not an allowed file type.");

    public static SubmissionException RateLimited(int retryAfterSeconds) =>
        new(
            SubmissionFailureKind.RateLimited,
            SubmissionErrorCodes.RateLimited,
            "The request was rate limited.")
        {
            RetryAfterSeconds = retryAfterSeconds,
        };

    public static SubmissionException IdempotencyConflict() =>
        new(
            SubmissionFailureKind.IdempotencyConflict,
            SubmissionErrorCodes.IdempotencyConflict,
            "The idempotency key was reused with different content.");

    public static SubmissionException OpportunityClosed() =>
        new(
            SubmissionFailureKind.OpportunityClosed,
            SubmissionErrorCodes.OpportunityClosed,
            "The opportunity is unavailable.");

    public static SubmissionException SelectionStale() =>
        new(
            SubmissionFailureKind.SelectionStale,
            SubmissionErrorCodes.SelectionStale,
            "The selected department or service is unavailable.");

    public static SubmissionException DependencyUnavailable() =>
        new(
            SubmissionFailureKind.DependencyUnavailable,
            SubmissionErrorCodes.DependencyUnavailable,
            "A required dependency is temporarily unavailable.");

    public static SubmissionException SurfaceDisabled() =>
        new(
            SubmissionFailureKind.SurfaceDisabled,
            SubmissionErrorCodes.DependencyUnavailable,
            "This submission surface is unavailable.");
}
