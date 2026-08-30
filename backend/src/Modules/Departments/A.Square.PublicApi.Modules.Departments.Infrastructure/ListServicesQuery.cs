using A.Square.PublicApi.Modules.Departments.Application;
using A.Square.PublicApi.Modules.Departments.Domain;
using A.Square.PublicApi.Persistence;
using Microsoft.EntityFrameworkCore;

namespace A.Square.PublicApi.Modules.Departments.Infrastructure;

internal sealed class ListServicesQuery : IListServicesQuery
{
    private readonly PublicWebsiteDbContext _dbContext;

    public ListServicesQuery(PublicWebsiteDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<ServiceListItemDto>?> ExecuteAsync(
        string? departmentSlug,
        CancellationToken cancellationToken)
    {
        if (departmentSlug is not null)
        {
            var publishedDepartmentExists = await (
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
                    join department in _dbContext.Set<Department>().AsNoTracking()
                        on entry.DepartmentId equals department.Id
                    where !catalog.IsArchived
                        && catalog.PublishedRevisionId != null
                        && catalog.SingletonKey == 1
                        && department.Slug == departmentSlug
                        && department.IsPublished
                        && !department.IsArchived
                        && department.PublishedRevisionId != null
                    select department.Id)
                .AnyAsync(cancellationToken);

            if (!publishedDepartmentExists)
            {
                return null;
            }
        }

        return await (
                from departmentCatalog in _dbContext.Set<DepartmentCatalog>().AsNoTracking()
                join departmentCatalogRevision in _dbContext.Set<DepartmentCatalogRevision>().AsNoTracking()
                    on new
                    {
                        DepartmentCatalogId = departmentCatalog.Id,
                        Id = departmentCatalog.PublishedRevisionId!.Value,
                    }
                    equals new
                    {
                        departmentCatalogRevision.DepartmentCatalogId,
                        departmentCatalogRevision.Id,
                    }
                join departmentEntry in _dbContext.Set<DepartmentCatalogEntry>().AsNoTracking()
                    on departmentCatalogRevision.Id equals departmentEntry.DepartmentCatalogRevisionId
                join department in _dbContext.Set<Department>().AsNoTracking()
                    on departmentEntry.DepartmentId equals department.Id
                join departmentRevision in _dbContext.Set<DepartmentRevision>().AsNoTracking()
                    on new
                    {
                        DepartmentId = department.Id,
                        Id = department.PublishedRevisionId!.Value,
                    }
                    equals new
                    {
                        departmentRevision.DepartmentId,
                        departmentRevision.Id,
                    }
                join serviceCatalog in _dbContext.Set<ServiceCatalog>().AsNoTracking()
                    on department.Id equals serviceCatalog.DepartmentId
                join serviceCatalogRevision in _dbContext.Set<ServiceCatalogRevision>().AsNoTracking()
                    on new
                    {
                        ServiceCatalogId = serviceCatalog.Id,
                        Id = serviceCatalog.PublishedRevisionId!.Value,
                    }
                    equals new
                    {
                        serviceCatalogRevision.ServiceCatalogId,
                        serviceCatalogRevision.Id,
                    }
                join serviceEntry in _dbContext.Set<ServiceCatalogEntry>().AsNoTracking()
                    on serviceCatalogRevision.Id equals serviceEntry.ServiceCatalogRevisionId
                join service in _dbContext.Set<Service>().AsNoTracking()
                    on serviceEntry.ServiceId equals service.Id
                join serviceRevision in _dbContext.Set<ServiceRevision>().AsNoTracking()
                    on new
                    {
                        ServiceId = service.Id,
                        Id = service.PublishedRevisionId!.Value,
                    }
                    equals new
                    {
                        serviceRevision.ServiceId,
                        serviceRevision.Id,
                    }
                where !departmentCatalog.IsArchived
                    && departmentCatalog.PublishedRevisionId != null
                    && departmentCatalog.SingletonKey == 1
                    && department.IsPublished
                    && !department.IsArchived
                    && department.PublishedRevisionId != null
                    && !serviceCatalog.IsArchived
                    && serviceCatalog.PublishedRevisionId != null
                    && serviceEntry.DepartmentId == department.Id
                    && service.DepartmentId == department.Id
                    && service.IsPublished
                    && !service.IsArchived
                    && service.PublishedRevisionId != null
                    && (departmentSlug == null || department.Slug == departmentSlug)
                orderby departmentEntry.DisplayOrder,
                    department.Slug,
                    serviceEntry.DisplayOrder,
                    serviceRevision.Title,
                    service.Id
                select new ServiceListItemDto(
                    service.Slug,
                    serviceRevision.Title,
                    serviceRevision.Description,
                    department.Slug,
                    departmentRevision.Name))
            .ToListAsync(cancellationToken);
    }
}
