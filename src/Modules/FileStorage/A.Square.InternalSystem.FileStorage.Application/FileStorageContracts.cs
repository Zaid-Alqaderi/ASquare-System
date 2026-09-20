namespace A.Square.InternalSystem.FileStorage.Application;

public interface IFileObjectStore
{
    string ContainerName { get; }

    Task UploadAsync(
        string containerName,
        string blobKey,
        Stream content,
        string contentType,
        long sizeBytes,
        string sha256Hash,
        CancellationToken cancellationToken);

    Task<bool> ExistsAsync(string containerName, string blobKey, CancellationToken cancellationToken);

    Task<Stream> OpenReadAsync(string containerName, string blobKey, CancellationToken cancellationToken);

    Task DeleteIfExistsAsync(string containerName, string blobKey, CancellationToken cancellationToken);
}

public interface IFileScanner
{
    Task<FileScanVerdict> ScanAsync(FileScanRequest request, CancellationToken cancellationToken);
}

public sealed record FileScanRequest(
    string OriginalFileName,
    string ContentType,
    long SizeBytes,
    string Sha256Hash,
    string TemporaryFilePath);

public enum FileScanVerdict
{
    Clean = 1,
    Infected = 2,
    Failed = 3,
}

public sealed class FileStorageUnavailableException(string message) : Exception(message);

public sealed class FileStorageNotFoundException : Exception;

public sealed class FileStorageConsistencyException(Exception operationFailure, Exception compensationFailure)
    : Exception("File storage and metadata persistence could not be kept consistent.", operationFailure)
{
    public Exception CompensationFailure { get; } = compensationFailure;
}
