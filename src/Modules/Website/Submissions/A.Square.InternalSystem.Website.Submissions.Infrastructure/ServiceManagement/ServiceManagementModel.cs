using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Services.Domain;
using A.Square.InternalSystem.Website.Submissions.Application.ServiceManagement;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Website.Submissions.Infrastructure.ServiceManagement;

/// <summary>Shared loaders and DTO mapping for the Services command and query handlers.</summary>
internal static class ServiceManagementModel
{
    public static async Task<Service?> LoadServiceAsync(
        IInternalSystemDbSession dbContext,
        Guid serviceId,
        bool tracking,
        CancellationToken cancellationToken)
    {
        var query = tracking
            ? dbContext.Set<Service>().AsQueryable()
            : dbContext.Set<Service>().AsNoTracking();

        return await query
            .Include(service => service.ActiveDraftRevision)
            .Include(service => service.PublishedRevision)
            .FirstOrDefaultAsync(service => service.Id == serviceId, cancellationToken);
    }

    public static async Task<ServiceCatalog?> LoadCatalogAsync(
        IInternalSystemDbSession dbContext,
        Guid departmentId,
        bool tracking,
        CancellationToken cancellationToken)
    {
        var query = tracking
            ? dbContext.Set<ServiceCatalog>().AsQueryable()
            : dbContext.Set<ServiceCatalog>().AsNoTracking();

        return await query
            .Include(catalog => catalog.ActiveDraftRevision)
            .Include(catalog => catalog.PublishedRevision)
            .FirstOrDefaultAsync(catalog => catalog.DepartmentId == departmentId, cancellationToken);
    }

    public static async Task<IReadOnlyList<ServiceCatalogEntry>> LoadCatalogEntriesAsync(
        IInternalSystemDbSession dbContext,
        ServiceCatalog catalog,
        CancellationToken cancellationToken)
    {
        var revisionIds = new List<Guid>();
        if (catalog.ActiveDraftRevisionId is Guid draftId)
        {
            revisionIds.Add(draftId);
        }

        if (catalog.PublishedRevisionId is Guid publishedId &&
            catalog.PublishedRevisionId != catalog.ActiveDraftRevisionId)
        {
            revisionIds.Add(publishedId);
        }

        if (revisionIds.Count == 0)
        {
            return Array.Empty<ServiceCatalogEntry>();
        }

        return await dbContext.Set<ServiceCatalogEntry>()
            .AsNoTracking()
            .Where(entry => revisionIds.Contains(entry.ServiceCatalogRevisionId))
            .OrderBy(entry => entry.DisplayOrder)
            .ToListAsync(cancellationToken);
    }

    public static InternalServiceDetailDto MapService(Service service) =>
        new(
            service.Id,
            service.DepartmentId,
            service.Slug,
            service.Title,
            service.Description,
            service.IsPublished,
            service.DisplayOrder,
            service.IsArchived,
            service.RowVersion,
            service.ActiveDraftRevision is null ? null : MapRevision(service.ActiveDraftRevision),
            service.PublishedRevision is null ? null : MapRevision(service.PublishedRevision),
            service.CreatedAt,
            service.UpdatedAt);

    public static InternalServiceRevisionDto MapRevision(ServiceRevision revision) =>
        new(
            revision.Id,
            revision.Title,
            revision.Description,
            revision.CreatedAt,
            revision.CreatedByTenantId,
            revision.CreatedByObjectId);

    public static InternalServiceCatalogDto MapCatalog(
        ServiceCatalog catalog,
        IReadOnlyList<ServiceCatalogEntry> entries) =>
        new(
            catalog.Id,
            catalog.DepartmentId,
            catalog.RowVersion,
            catalog.IsArchived,
            catalog.ActiveDraftRevision is null
                ? null
                : MapCatalogRevision(catalog.ActiveDraftRevision, entries),
            catalog.PublishedRevision is null
                ? null
                : MapCatalogRevision(catalog.PublishedRevision, entries),
            catalog.CreatedAt,
            catalog.UpdatedAt);

    private static InternalServiceCatalogRevisionDto MapCatalogRevision(
        ServiceCatalogRevision revision,
        IReadOnlyList<ServiceCatalogEntry> allEntries) =>
        new(
            revision.Id,
            allEntries
                .Where(entry => entry.ServiceCatalogRevisionId == revision.Id)
                .OrderBy(entry => entry.DisplayOrder)
                .Select(entry => new InternalServiceCatalogEntryDto(entry.ServiceId, entry.DisplayOrder))
                .ToList(),
            revision.CreatedAt,
            revision.CreatedByTenantId,
            revision.CreatedByObjectId);
}
