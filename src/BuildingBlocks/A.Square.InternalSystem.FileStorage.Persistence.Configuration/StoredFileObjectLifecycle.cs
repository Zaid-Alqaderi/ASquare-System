using A.Square.InternalSystem.FileStorage.Domain;
using A.Square.InternalSystem.Persistence.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.FileStorage.Persistence.Configuration;

/// <summary>
/// Shared write boundary for private stored-object metadata. It operates on the single ratified
/// <see cref="StoredFileObject"/> entity (table <c>internal.stored_file_objects</c>, mapped by
/// <c>FileStorage.Persistence</c>); there is no second mapping for this table.
/// </summary>
public interface IStoredFileObjectLifecycle
{
    void Stage(NewStoredFileObject fileObject);

    Task SetScanResultAsync(Guid storedFileObjectId, string scanStatus, DateTimeOffset scannedAt, CancellationToken cancellationToken);
}

public sealed record NewStoredFileObject(
    Guid Id,
    string BlobContainer,
    string BlobKey,
    string ContentType,
    long SizeBytes,
    string Sha256Hash,
    DateTimeOffset CreatedAt);

public sealed class StoredFileObjectLifecycle(IInternalSystemDbSession db) : IStoredFileObjectLifecycle
{
    public void Stage(NewStoredFileObject fileObject)
    {
        ArgumentNullException.ThrowIfNull(fileObject);
        db.Add(new StoredFileObject(
            fileObject.Id,
            fileObject.BlobContainer,
            fileObject.BlobKey,
            fileObject.ContentType,
            fileObject.SizeBytes,
            fileObject.Sha256Hash,
            FileScanStatuses.Pending,
            scannedAt: null,
            fileObject.CreatedAt));
    }

    public async Task SetScanResultAsync(
        Guid storedFileObjectId,
        string scanStatus,
        DateTimeOffset scannedAt,
        CancellationToken cancellationToken)
    {
        var fileObject = await db.Set<StoredFileObject>()
            .SingleAsync(candidate => candidate.Id == storedFileObjectId, cancellationToken);

        // The domain type exposes private setters; the tracked entry is the write path for scan results.
        var entry = db.ChangeTracker.Entries<StoredFileObject>()
            .Single(candidate => ReferenceEquals(candidate.Entity, fileObject));
        entry.Property(candidate => candidate.ScanStatus).CurrentValue = scanStatus;
        entry.Property(candidate => candidate.ScannedAt).CurrentValue = scannedAt;
    }
}
