using A.Square.InternalSystem.FileStorage.Application;
using A.Square.InternalSystem.FileStorage.Domain;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Persistence;

public sealed class DatabaseStoredFileObjectService(InternalSystemDbContext database) : IStoredFileObjectService
{
    public Task RegisterAsync(RegisterStoredFileObjectRequest request, CancellationToken cancellationToken = default)
    {
        var entity = new StoredFileObject(
            request.Id,
            request.BlobContainer,
            request.BlobKey,
            request.ContentType,
            request.SizeBytes,
            request.Sha256Hash,
            request.ScanStatus,
            request.ScannedAt,
            request.CreatedAt);
        database.StoredFileObjects.Add(entity);
        return Task.CompletedTask;
    }

    public async Task SetScanResultAsync(
        Guid id,
        string scanStatus,
        DateTimeOffset scannedAt,
        CancellationToken cancellationToken = default)
    {
        if (!FileScanStatuses.All.Contains(scanStatus) || scanStatus == FileScanStatuses.Pending)
        {
            throw new ArgumentException("A terminal scan status is required.", nameof(scanStatus));
        }

        var entity = await database.StoredFileObjects.SingleAsync(item => item.Id == id, cancellationToken);

        // The domain type exposes private setters; the tracked entry is the write path for scan results.
        var entry = database.Entry(entity);
        entry.Property(item => item.ScanStatus).CurrentValue = scanStatus;
        entry.Property(item => item.ScannedAt).CurrentValue = scannedAt;
    }

    public async Task<StoredFileObjectRecord?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var entity = await database.StoredFileObjects
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        return entity is null
            ? null
            : new StoredFileObjectRecord(
                entity.Id,
                entity.BlobContainer,
                entity.BlobKey,
                entity.ContentType,
                entity.SizeBytes,
                entity.ScanStatus);
    }
}
