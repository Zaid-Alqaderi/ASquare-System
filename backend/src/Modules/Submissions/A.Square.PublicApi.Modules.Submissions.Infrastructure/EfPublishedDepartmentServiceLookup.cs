using A.Square.PublicApi.Modules.Departments.Domain;
using A.Square.PublicApi.Modules.Submissions.Application;
using A.Square.PublicApi.Persistence;
using Microsoft.EntityFrameworkCore;

namespace A.Square.PublicApi.Modules.Submissions.Infrastructure;

internal sealed class EfPublishedDepartmentServiceLookup : IPublishedDepartmentServiceLookup
{
    private readonly PublicWebsiteDbContext _dbContext;

    public EfPublishedDepartmentServiceLookup(PublicWebsiteDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<PublishedDepartmentSelection?> FindAsync(
        string departmentSlug,
        string? serviceSlug,
        CancellationToken cancellationToken)
    {
        var department = await _dbContext.Set<Department>()
            .AsNoTracking()
            .SingleOrDefaultAsync(
                item => item.Slug == departmentSlug && item.IsPublished,
                cancellationToken);
        if (department is null)
        {
            return null;
        }

        if (serviceSlug is null)
        {
            return new PublishedDepartmentSelection
            {
                DepartmentId = department.Id,
                DepartmentSlug = department.Slug,
            };
        }

        var service = await _dbContext.Set<Service>()
            .AsNoTracking()
            .SingleOrDefaultAsync(
                item => item.Slug == serviceSlug
                    && item.DepartmentId == department.Id
                    && item.IsPublished,
                cancellationToken);
        if (service is null)
        {
            return null;
        }

        return new PublishedDepartmentSelection
        {
            DepartmentId = department.Id,
            DepartmentSlug = department.Slug,
            ServiceId = service.Id,
            ServiceSlug = service.Slug,
        };
    }
}
