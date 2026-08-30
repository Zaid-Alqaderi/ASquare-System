using A.Square.PublicApi.Modules.Submissions.Application;
using A.Square.PublicApi.Modules.Submissions.Domain;
using A.Square.PublicApi.Persistence;
using Microsoft.EntityFrameworkCore;

namespace A.Square.PublicApi.Modules.Submissions.Infrastructure;

internal sealed class EfReferencedStorageKeyLookup : IReferencedStorageKeyLookup
{
    private readonly PublicWebsiteDbContext _dbContext;

    public EfReferencedStorageKeyLookup(PublicWebsiteDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<bool> IsReferencedAsync(string storageKey, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(storageKey))
        {
            return false;
        }

        if (await _dbContext.Set<CvFile>()
                .AsNoTracking()
                .AnyAsync(file => file.StorageKey == storageKey, cancellationToken))
        {
            return true;
        }

        return await _dbContext.Set<ServiceRequestAttachment>()
            .AsNoTracking()
            .AnyAsync(attachment => attachment.StorageKey == storageKey, cancellationToken);
    }
}
