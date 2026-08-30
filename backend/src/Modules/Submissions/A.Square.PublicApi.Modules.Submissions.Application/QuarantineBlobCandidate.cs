namespace A.Square.PublicApi.Modules.Submissions.Application;

public sealed class QuarantineBlobCandidate
{
    public required string StorageKey { get; init; }

    public required DateTimeOffset LastModifiedUtc { get; init; }
}
