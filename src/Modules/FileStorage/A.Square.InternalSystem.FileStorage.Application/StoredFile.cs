namespace A.Square.InternalSystem.FileStorage;

public sealed class StoredFile
{
    public required Guid Id { get; init; }

    public required string OriginalFileName { get; init; }

    public required string StoredFileName { get; init; }

    public required string RelativePath { get; init; }

    public required long Size { get; init; }

    public string? ContentType { get; init; }

    public required DateTimeOffset CreatedAt { get; init; }
}
