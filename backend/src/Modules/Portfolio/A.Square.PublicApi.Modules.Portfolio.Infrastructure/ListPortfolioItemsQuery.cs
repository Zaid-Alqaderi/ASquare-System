using A.Square.PublicApi.Modules.Departments.Domain;
using A.Square.PublicApi.Modules.Portfolio.Application;
using A.Square.PublicApi.Modules.Portfolio.Domain;
using A.Square.PublicApi.Persistence;
using Microsoft.EntityFrameworkCore;

namespace A.Square.PublicApi.Modules.Portfolio.Infrastructure;

internal sealed class ListPortfolioItemsQuery : IListPortfolioItemsQuery
{
    private readonly PublicWebsiteDbContext _dbContext;

    public ListPortfolioItemsQuery(PublicWebsiteDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<PortfolioPageDto?> ExecuteAsync(
        string? departmentSlug,
        bool? featured,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        if (departmentSlug is not null)
        {
            var publishedDepartmentExists = await _dbContext.Set<Department>()
                .AsNoTracking()
                .AnyAsync(
                    department =>
                        department.Slug == departmentSlug && department.IsPublished,
                    cancellationToken);

            if (!publishedDepartmentExists)
            {
                return null;
            }
        }

        var filteredQuery =
            from item in _dbContext.Set<PortfolioItem>().AsNoTracking()
            join department in _dbContext.Set<Department>().AsNoTracking()
                on item.DepartmentId equals department.Id
            where item.IsPublished
                && department.IsPublished
                && (departmentSlug == null || department.Slug == departmentSlug)
                && (featured == null || item.IsFeatured == featured.Value)
            select new
            {
                item.Id,
                item.Title,
                item.Summary,
                item.Details,
                item.ExternalUrl,
                item.CompletedOn,
                item.IsFeatured,
                item.DisplayOrder,
                DepartmentDisplayOrder = department.DisplayOrder,
                DepartmentSlug = department.Slug,
                DepartmentName = department.Name,
            };

        var totalCount = await filteredQuery.CountAsync(cancellationToken);

        var totalPages = totalCount == 0
            ? 0
            : (int)Math.Ceiling(totalCount / (double)pageSize);

        // Use 64-bit arithmetic so large page values cannot overflow Skip.
        var skip = ((long)page - 1L) * pageSize;

        IReadOnlyList<PortfolioListItemDto> items;
        if (skip >= totalCount || skip > int.MaxValue)
        {
            items = Array.Empty<PortfolioListItemDto>();
        }
        else
        {
            items = await filteredQuery
                .OrderBy(row => row.DisplayOrder)
                .ThenBy(row => row.DepartmentDisplayOrder)
                .ThenBy(row => row.DepartmentSlug)
                .ThenBy(row => row.Title)
                .ThenBy(row => row.Id)
                .Skip((int)skip)
                .Take(pageSize)
                .Select(row => new PortfolioListItemDto(
                    row.Title,
                    row.Summary,
                    row.Details,
                    row.ExternalUrl,
                    row.CompletedOn,
                    row.IsFeatured,
                    row.DepartmentSlug,
                    row.DepartmentName))
                .ToListAsync(cancellationToken);
        }

        return new PortfolioPageDto(
            items,
            page,
            pageSize,
            totalCount,
            totalPages);
    }
}
