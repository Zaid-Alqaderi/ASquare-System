using A.Square.PublicApi.Modules.Departments.Application;
using A.Square.PublicApi.Modules.Departments.Domain;
using A.Square.PublicApi.Persistence;
using Microsoft.EntityFrameworkCore;

namespace A.Square.PublicApi.Modules.Departments.Infrastructure;

internal sealed class ListDepartmentsQuery : IListDepartmentsQuery
{
    private readonly PublicWebsiteDbContext _dbContext;

    public ListDepartmentsQuery(PublicWebsiteDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<DepartmentListItemDto>> ExecuteAsync(
        CancellationToken cancellationToken)
    {
        return await (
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
                join revision in _dbContext.Set<DepartmentRevision>().AsNoTracking()
                    on new
                    {
                        DepartmentId = department.Id,
                        Id = department.PublishedRevisionId!.Value,
                    }
                    equals new
                    {
                        revision.DepartmentId,
                        revision.Id,
                    }
                where !catalog.IsArchived
                    && catalog.PublishedRevisionId != null
                    && catalog.SingletonKey == 1
                    && department.IsPublished
                    && !department.IsArchived
                    && department.PublishedRevisionId != null
                    && department.PublicRouteKey != null
                orderby entry.DisplayOrder, department.Slug
                select new DepartmentListItemDto(
                    department.PublicRouteKey!,
                    department.Slug,
                    revision.Name,
                    revision.Summary,
                    entry.DisplayOrder))
            .ToListAsync(cancellationToken);
    }
}
