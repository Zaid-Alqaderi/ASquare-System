namespace A.Square.PublicApi.Modules.Submissions.Application;

public enum SubmissionFailureKind
{
    Validation,
    FileTooLarge,
    FileType,
    RateLimited,
    IdempotencyConflict,
    OpportunityClosed,
    SelectionStale,
    DependencyUnavailable,
    SurfaceDisabled,
}
