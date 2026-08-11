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
        return await _dbContext.Set<Department>()
            .AsNoTracking()
            .Where(department => department.IsPublished)
            .OrderBy(department => department.DisplayOrder)
            .ThenBy(department => department.Slug)
            .Select(department => new DepartmentListItemDto(
                department.Slug,
                department.Name,
                department.Summary))
            .ToListAsync(cancellationToken);
    }
}
