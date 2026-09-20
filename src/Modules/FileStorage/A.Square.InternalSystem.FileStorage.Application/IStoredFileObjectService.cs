namespace A.Square.InternalSystem.FileStorage.Application;

public sealed record StoredFileObjectRecord(
    Guid Id,
    string BlobContainer,
    string BlobKey,
    string ContentType,
    long SizeBytes,
    string ScanStatus);

public sealed record RegisterStoredFileObjectRequest(
    Guid Id,
    string BlobContainer,
    string BlobKey,
    string ContentType,
    long SizeBytes,
    string Sha256Hash,
    string ScanStatus,
    DateTimeOffset? ScannedAt,
    DateTimeOffset CreatedAt);

public interface IStoredFileObjectService
{
    Task RegisterAsync(RegisterStoredFileObjectRequest request, CancellationToken cancellationToken = default);

    Task<StoredFileObjectRecord?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default);
}
