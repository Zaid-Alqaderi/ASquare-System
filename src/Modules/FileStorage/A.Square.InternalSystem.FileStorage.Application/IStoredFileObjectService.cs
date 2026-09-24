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

/// <summary>
/// The single writer for <c>stored_file_objects</c>. Changes are staged on the shared unit of work; the
/// caller's <c>SaveChanges</c> commits them together with its own rows.
/// </summary>
public interface IStoredFileObjectService
{
    Task RegisterAsync(RegisterStoredFileObjectRequest request, CancellationToken cancellationToken = default);

    Task<StoredFileObjectRecord?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task SetScanResultAsync(
        Guid id,
        string scanStatus,
        DateTimeOffset scannedAt,
        CancellationToken cancellationToken = default);
}
