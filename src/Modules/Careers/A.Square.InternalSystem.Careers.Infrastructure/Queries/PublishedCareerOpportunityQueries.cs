using A.Square.InternalSystem.Careers.Application.Contracts;
using A.Square.InternalSystem.Careers.Application.Ports;
using A.Square.InternalSystem.Careers.Domain;
using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Website.Content.Domain;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Careers.Infrastructure.Queries;

internal sealed class PublishedCareerOpportunityQueries(IInternalSystemDbSession dbContext)
    : IPublishedCareerOpportunityQueries
{
    private const int DefaultPage = 1;
    private const int DefaultPageSize = 12;
    private const int MaxPageSize = 50;

    public async Task<CareerOpportunityPageDto> ListOpenAsync(
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var normalizedPage = page < 1 ? DefaultPage : page;
        var normalizedPageSize = pageSize < 1
            ? DefaultPageSize
            : Math.Min(pageSize, MaxPageSize);

        var openQuery =
            from opportunity in dbContext.Set<CareerOpportunity>().AsNoTracking()
            join department in dbContext.Set<DepartmentPageContent>().AsNoTracking()
                on opportunity.DepartmentId equals department.OrganizationDepartmentId
            where opportunity.Status == CareerOpportunityStatuses.Open
                && opportunity.PublishedAt != null
                && !department.IsArchived
                && department.IsPublished
                && department.PublishedRevisionId != null
            select new { opportunity, department };

        var totalCount = await openQuery.CountAsync(cancellationToken);
        var totalPages = totalCount == 0
            ? 0
            : (int)Math.Ceiling(totalCount / (double)normalizedPageSize);

        var rows = await openQuery
            .OrderBy(row => row.opportunity.DisplayOrder)
            .ThenByDescending(row => row.opportunity.PublishedAt)
            .ThenBy(row => row.opportunity.Slug)
            .Skip((normalizedPage - 1) * normalizedPageSize)
            .Take(normalizedPageSize)
            .ToListAsync(cancellationToken);

        var revisionIds = rows
            .Select(row => row.department.PublishedRevisionId!.Value)
            .Distinct()
            .ToArray();
        var revisions = await dbContext.Set<DepartmentRevision>()
            .AsNoTracking()
            .Where(revision => revisionIds.Contains(revision.Id))
            .ToDictionaryAsync(revision => revision.Id, cancellationToken);

        var items = new List<CareerOpportunityListItemDto>(rows.Count);
        foreach (var row in rows)
        {
            if (!revisions.TryGetValue(row.department.PublishedRevisionId!.Value, out var revision))
            {
                continue;
            }

            items.Add(new CareerOpportunityListItemDto(
                row.opportunity.Id,
                row.opportunity.Title,
                row.opportunity.Slug,
                row.opportunity.Summary,
                row.opportunity.EngagementType,
                FormatDeadline(row.opportunity.Deadline),
                row.department.Slug,
                revision.Name));
        }

        return new CareerOpportunityPageDto(
            items,
            normalizedPage,
            normalizedPageSize,
            totalCount,
            totalPages);
    }

    public async Task<CareerOpportunityDetailDto?> GetOpenBySlugAsync(
        string slug,
        CancellationToken cancellationToken)
    {
        var normalizedSlug = slug.Trim();
        var opportunity = await dbContext.Set<CareerOpportunity>()
            .AsNoTracking()
            .Where(entity =>
                entity.Slug == normalizedSlug
                && entity.Status == CareerOpportunityStatuses.Open
                && entity.PublishedAt != null)
            .SingleOrDefaultAsync(cancellationToken);
        if (opportunity is null)
        {
            return null;
        }

        var department = await dbContext.Set<DepartmentPageContent>()
            .AsNoTracking()
            .Include(entity => entity.PublishedRevision)
            .Where(entity =>
                !entity.IsArchived
                && entity.IsPublished
                && entity.OrganizationDepartmentId == opportunity.DepartmentId)
            .SingleOrDefaultAsync(cancellationToken);
        if (department?.PublishedRevision is null)
        {
            return null;
        }

        var skills = await dbContext.Set<OpportunitySkill>()
            .AsNoTracking()
            .Where(skill => skill.OpportunityId == opportunity.Id)
            .OrderBy(skill => skill.DisplayOrder)
            .Select(skill => skill.SkillName)
            .ToListAsync(cancellationToken);

        return new CareerOpportunityDetailDto(
            opportunity.Title,
            opportunity.Slug,
            opportunity.Summary,
            opportunity.Description,
            opportunity.EngagementType,
            FormatDeadline(opportunity.Deadline),
            department.Slug,
            department.PublishedRevision.Name,
            skills);
    }

    private static string? FormatDeadline(DateTimeOffset? deadline) =>
        deadline?.ToUniversalTime().ToString("O");
}
