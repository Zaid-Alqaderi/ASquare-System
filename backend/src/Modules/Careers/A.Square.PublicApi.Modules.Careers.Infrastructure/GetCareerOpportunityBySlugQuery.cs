using A.Square.PublicApi.Modules.Careers.Application;
using A.Square.PublicApi.Modules.Careers.Domain;
using A.Square.PublicApi.Modules.Departments.Domain;
using A.Square.PublicApi.Persistence;
using Microsoft.EntityFrameworkCore;

namespace A.Square.PublicApi.Modules.Careers.Infrastructure;

internal sealed class GetCareerOpportunityBySlugQuery : IGetCareerOpportunityBySlugQuery
{
    private readonly PublicWebsiteDbContext _dbContext;
    private readonly TimeProvider _timeProvider;

    public GetCareerOpportunityBySlugQuery(
        PublicWebsiteDbContext dbContext,
        TimeProvider timeProvider)
    {
        _dbContext = dbContext;
        _timeProvider = timeProvider;
    }

    public async Task<CareerOpportunityDetailDto?> ExecuteAsync(
        string slug,
        CancellationToken cancellationToken)
    {
        var utcNow = _timeProvider.GetUtcNow();

        var opportunity = await (
            from item in _dbContext.Set<CareerOpportunity>().AsNoTracking()
            join department in _dbContext.Set<Department>().AsNoTracking()
                on item.DepartmentId equals department.Id
            where item.Slug == slug
                && item.Status == CareerOpportunityStatuses.Open
                && item.PublishedAt != null
                && item.PublishedAt <= utcNow
                && (item.Deadline == null || item.Deadline >= utcNow)
                && department.IsPublished
            select new
            {
                item.Id,
                item.Title,
                item.Slug,
                item.Summary,
                item.Description,
                item.EngagementType,
                item.Deadline,
                DepartmentSlug = department.Slug,
                DepartmentName = department.Name,
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (opportunity is null)
        {
            return null;
        }

        var skills = await _dbContext.Set<OpportunitySkill>()
            .AsNoTracking()
            .Where(skill => skill.OpportunityId == opportunity.Id)
            .OrderBy(skill => skill.DisplayOrder)
            .ThenBy(skill => skill.SkillName)
            .ThenBy(skill => skill.Id)
            .Select(skill => skill.SkillName)
            .ToListAsync(cancellationToken);

        return new CareerOpportunityDetailDto(
            opportunity.Title,
            opportunity.Slug,
            opportunity.Summary,
            opportunity.Description,
            opportunity.EngagementType,
            opportunity.Deadline,
            opportunity.DepartmentSlug,
            opportunity.DepartmentName,
            skills);
    }
}
