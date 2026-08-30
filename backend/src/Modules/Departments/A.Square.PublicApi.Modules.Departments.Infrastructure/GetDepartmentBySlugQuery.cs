using A.Square.PublicApi.Modules.Departments.Application;
using A.Square.PublicApi.Modules.Departments.Domain;
using A.Square.PublicApi.Persistence;
using Microsoft.EntityFrameworkCore;

namespace A.Square.PublicApi.Modules.Departments.Infrastructure;

internal sealed class GetDepartmentBySlugQuery : IGetDepartmentBySlugQuery
{
    private readonly PublicWebsiteDbContext _dbContext;

    public GetDepartmentBySlugQuery(PublicWebsiteDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<DepartmentDetailDto?> ExecuteAsync(
        string slug,
        CancellationToken cancellationToken)
    {
        var department = await (
                from catalog in _dbContext.Set<DepartmentCatalog>().AsNoTracking()
                join catalogRevision in _dbContext.Set<DepartmentCatalogRevision>().AsNoTracking()
                    on new
                    {
                        DepartmentCatalogId = catalog.Id,
                        Id = catalog.PublishedRevisionId!.Value,
                    }
                    equals new
                    {
                        catalogRevision.DepartmentCatalogId,
                        catalogRevision.Id,
                    }
                join entry in _dbContext.Set<DepartmentCatalogEntry>().AsNoTracking()
                    on catalogRevision.Id equals entry.DepartmentCatalogRevisionId
                join root in _dbContext.Set<Department>().AsNoTracking()
                    on entry.DepartmentId equals root.Id
                join revision in _dbContext.Set<DepartmentRevision>().AsNoTracking()
                    on new
                    {
                        DepartmentId = root.Id,
                        Id = root.PublishedRevisionId!.Value,
                    }
                    equals new
                    {
                        revision.DepartmentId,
                        revision.Id,
                    }
                where !catalog.IsArchived
                    && catalog.PublishedRevisionId != null
                    && catalog.SingletonKey == 1
                    && root.Slug == slug
                    && root.IsPublished
                    && !root.IsArchived
                    && root.PublishedRevisionId != null
                    && root.PublicRouteKey != null
                select new
                {
                    root.Id,
                    PublicRouteKey = root.PublicRouteKey!,
                    root.Slug,
                    revision.Name,
                    revision.Summary,
                    revision.Description,
                    revision.Tagline,
                    revision.ShortDescription,
                    revision.ListingTitle,
                    revision.ListingBody,
                    revision.LeadershipParagraph,
                    entry.DisplayOrder,
                    RevisionId = revision.Id,
                })
            .SingleOrDefaultAsync(cancellationToken);

        if (department is null)
        {
            return null;
        }

        var features = await _dbContext.Set<DepartmentFeatureRevision>()
            .AsNoTracking()
            .Where(feature => feature.DepartmentRevisionId == department.RevisionId)
            .OrderBy(feature => feature.DisplayOrder)
            .ThenBy(feature => feature.Title)
            .ThenBy(feature => feature.Id)
            .Select(feature => new DepartmentFeatureDto(
                feature.Title,
                feature.Description,
                feature.DisplayOrder))
            .ToListAsync(cancellationToken);

        var services = await (
                from catalog in _dbContext.Set<ServiceCatalog>().AsNoTracking()
                join catalogRevision in _dbContext.Set<ServiceCatalogRevision>().AsNoTracking()
                    on new
                    {
                        ServiceCatalogId = catalog.Id,
                        Id = catalog.PublishedRevisionId!.Value,
                    }
                    equals new
                    {
                        catalogRevision.ServiceCatalogId,
                        catalogRevision.Id,
                    }
                join entry in _dbContext.Set<ServiceCatalogEntry>().AsNoTracking()
                    on catalogRevision.Id equals entry.ServiceCatalogRevisionId
                join service in _dbContext.Set<Service>().AsNoTracking()
                    on entry.ServiceId equals service.Id
                join revision in _dbContext.Set<ServiceRevision>().AsNoTracking()
                    on new
                    {
                        ServiceId = service.Id,
                        Id = service.PublishedRevisionId!.Value,
                    }
                    equals new
                    {
                        revision.ServiceId,
                        revision.Id,
                    }
                where catalog.DepartmentId == department.Id
                    && !catalog.IsArchived
                    && catalog.PublishedRevisionId != null
                    && entry.DepartmentId == department.Id
                    && service.DepartmentId == department.Id
                    && service.IsPublished
                    && !service.IsArchived
                    && service.PublishedRevisionId != null
                orderby entry.DisplayOrder, revision.Title, service.Id
                select new DepartmentServiceDto(
                    service.Slug,
                    revision.Title,
                    revision.Description,
                    entry.DisplayOrder))
            .ToListAsync(cancellationToken);

        return new DepartmentDetailDto(
            department.PublicRouteKey,
            department.Slug,
            department.Name,
            department.Summary,
            department.Description,
            department.Tagline,
            department.ShortDescription,
            department.ListingTitle,
            department.ListingBody,
            department.LeadershipParagraph,
            department.DisplayOrder,
            features,
            services);
    }
}
