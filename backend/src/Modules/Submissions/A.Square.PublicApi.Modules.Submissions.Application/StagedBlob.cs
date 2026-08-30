namespace A.Square.PublicApi.Modules.Submissions.Application;

public sealed class StagedBlob
{
    public required string StorageKey { get; init; }

    public required string ContentType { get; init; }

    public required long SizeBytes { get; init; }

    public required string Sha256Hex { get; init; }
}
