namespace A.Square.InternalSystem.FileStorage;

public sealed class StoredFolder
{
    public required string RelativePath { get; init; }

    public required int FileCount { get; init; }

    public required long TotalSize { get; init; }

    public required IReadOnlyList<StoredFile> Files { get; init; }
}
