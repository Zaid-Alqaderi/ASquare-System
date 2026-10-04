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

/// <summary>
/// The single malware-scanning contract for every module. Implementations must fail closed: only a
/// definitive clean verdict may return <see cref="FileScanVerdict.Clean"/>; an unreachable scanner,
/// a timeout or any error returns <see cref="FileScanVerdict.Failed"/>.
/// </summary>
public interface IFileScanner
{
    Task<FileScanVerdict> ScanAsync(Stream content, string originalFileName, CancellationToken cancellationToken);

    async Task<FileScanVerdict> ScanAsync(FileScanRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        await using var content = new FileStream(
            request.TemporaryFilePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 81_920,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        return await ScanAsync(content, request.OriginalFileName, cancellationToken);
    }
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
    Malicious = 2,
    Failed = 3,
}

public sealed class FileStorageUnavailableException : Exception
{
    public FileStorageUnavailableException(string message) : base(message)
    {
    }

    public FileStorageUnavailableException(string message, Exception innerException) : base(message, innerException)
    {
    }
}

public sealed class FileStorageNotFoundException : Exception;

public sealed class FileStorageConsistencyException(Exception operationFailure, Exception compensationFailure)
    : Exception("File storage and metadata persistence could not be kept consistent.", operationFailure)
{
    public Exception CompensationFailure { get; } = compensationFailure;
}
