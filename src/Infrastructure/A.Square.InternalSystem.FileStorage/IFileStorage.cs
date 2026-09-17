namespace A.Square.InternalSystem.FileStorage;

public interface IFileStorage
{
    Task<StoredFile> SaveAsync(
        Stream content,
        string fileName,
        string? relativeDirectory = null,
        CancellationToken cancellationToken = default);

    Task<StoredFolder> SaveFolderAsync(
        string sourceDirectory,
        string? relativeDirectory = null,
        CancellationToken cancellationToken = default);

    Task<Stream> OpenReadAsync(
        string relativePath,
        CancellationToken cancellationToken = default);

    Task<bool> ExistsAsync(
        string relativePath,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(
        string relativePath,
        CancellationToken cancellationToken = default);
}
