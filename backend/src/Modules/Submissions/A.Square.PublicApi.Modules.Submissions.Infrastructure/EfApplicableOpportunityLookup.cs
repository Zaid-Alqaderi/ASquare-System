using A.Square.PublicApi.Modules.Careers.Domain;
using A.Square.PublicApi.Modules.Departments.Domain;
using A.Square.PublicApi.Modules.Submissions.Application;
using A.Square.PublicApi.Persistence;
using Microsoft.EntityFrameworkCore;

namespace A.Square.PublicApi.Modules.Submissions.Infrastructure;

internal sealed class EfApplicableOpportunityLookup : IApplicableOpportunityLookup
{
    private readonly PublicWebsiteDbContext _dbContext;
    private readonly TimeProvider _timeProvider;

    public EfApplicableOpportunityLookup(PublicWebsiteDbContext dbContext, TimeProvider timeProvider)
    {
        _dbContext = dbContext;
        _timeProvider = timeProvider;
    }

    public async Task<ApplicableOpportunity?> FindAsync(string slug, CancellationToken cancellationToken)
    {
        var utcNow = _timeProvider.GetUtcNow();
        return await (
            from item in _dbContext.Set<CareerOpportunity>().AsNoTracking()
            join department in _dbContext.Set<Department>().AsNoTracking()
                on item.DepartmentId equals department.Id
            where item.Slug == slug
                && item.Status == CareerOpportunityStatuses.Open
                && item.PublishedAt != null
                && item.PublishedAt <= utcNow
                && (item.Deadline == null || item.Deadline >= utcNow)
                && department.IsPublished
            select new ApplicableOpportunity
            {
                Id = item.Id,
                Slug = item.Slug,
            })
            .SingleOrDefaultAsync(cancellationToken);
    }
}
