using A.Square.PublicApi.Modules.Careers.Application;
using A.Square.PublicApi.Modules.Careers.Domain;
using A.Square.PublicApi.Modules.Departments.Domain;
using A.Square.PublicApi.Persistence;
using Microsoft.EntityFrameworkCore;

namespace A.Square.PublicApi.Modules.Careers.Infrastructure;

internal sealed class ListCareerOpportunitiesQuery : IListCareerOpportunitiesQuery
{
    private readonly PublicWebsiteDbContext _dbContext;
    private readonly TimeProvider _timeProvider;

    public ListCareerOpportunitiesQuery(
        PublicWebsiteDbContext dbContext,
        TimeProvider timeProvider)
    {
        _dbContext = dbContext;
        _timeProvider = timeProvider;
    }

    public async Task<CareerOpportunityPageDto?> ExecuteAsync(
        string? departmentSlug,
        string? engagementType,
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

        var utcNow = _timeProvider.GetUtcNow();

        var filteredQuery =
            from opportunity in _dbContext.Set<CareerOpportunity>().AsNoTracking()
            join department in _dbContext.Set<Department>().AsNoTracking()
                on opportunity.DepartmentId equals department.Id
            where opportunity.Status == CareerOpportunityStatuses.Open
                && opportunity.PublishedAt != null
                && opportunity.PublishedAt <= utcNow
                && (opportunity.Deadline == null || opportunity.Deadline >= utcNow)
                && department.IsPublished
                && (departmentSlug == null || department.Slug == departmentSlug)
                && (engagementType == null || opportunity.EngagementType == engagementType)
            select new
            {
                opportunity.Id,
                opportunity.Title,
                opportunity.Slug,
                opportunity.Summary,
                opportunity.EngagementType,
                opportunity.Deadline,
                opportunity.DisplayOrder,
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

        IReadOnlyList<CareerOpportunityListItemDto> items;
        if (skip >= totalCount || skip > int.MaxValue)
        {
            items = Array.Empty<CareerOpportunityListItemDto>();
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
                .Select(row => new CareerOpportunityListItemDto(
                    row.Title,
                    row.Slug,
                    row.Summary,
                    row.EngagementType,
                    row.Deadline,
                    row.DepartmentSlug,
                    row.DepartmentName))
                .ToListAsync(cancellationToken);
        }

        return new CareerOpportunityPageDto(
            items,
            page,
            pageSize,
            totalCount,
            totalPages);
    }
}
