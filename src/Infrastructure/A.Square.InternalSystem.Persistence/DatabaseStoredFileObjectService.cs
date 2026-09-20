using A.Square.InternalSystem.FileStorage.Application;
using A.Square.InternalSystem.FileStorage.Domain;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Persistence;

public sealed class DatabaseStoredFileObjectService(InternalSystemDbContext database) : IStoredFileObjectService
{
    public async Task RegisterAsync(RegisterStoredFileObjectRequest request, CancellationToken cancellationToken = default)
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
