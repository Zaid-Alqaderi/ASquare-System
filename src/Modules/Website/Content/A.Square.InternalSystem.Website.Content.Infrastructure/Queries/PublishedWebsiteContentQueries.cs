using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Services.Domain;
using A.Square.InternalSystem.Website.Content.Application.Contracts;
using A.Square.InternalSystem.Website.Content.Application.Ports;
using A.Square.InternalSystem.Website.Content.Domain;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Website.Content.Infrastructure.Queries;

internal sealed class PublishedWebsiteContentQueries(IInternalSystemDbSession dbContext)
    : IPublishedWebsiteContentQueries
{
    public async Task<SiteProfileDto?> GetSiteProfileAsync(CancellationToken cancellationToken)
    {
        var profile = await dbContext.Set<CompanyProfile>()
            .AsNoTracking()
            .Include(entity => entity.PublishedRevision)
            .Where(entity => !entity.IsArchived && entity.IsPublished && entity.PublishedRevisionId != null)
            .OrderBy(entity => entity.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);
        if (profile?.PublishedRevision is null)
        {
            return null;
        }

        var revision = profile.PublishedRevision;
        var values = await dbContext.Set<CompanyValueRevision>()
            .AsNoTracking()
            .Where(value => value.CompanyProfileRevisionId == revision.Id)
            .OrderBy(value => value.DisplayOrder)
            .Select(value => new SiteValueDto(value.Title, value.Description, value.DisplayOrder))
            .ToListAsync(cancellationToken);

        var channels = await LoadPublishedContactChannelsAsync(cancellationToken);
        return new SiteProfileDto(
            revision.Name,
            revision.Tagline,
            revision.Definition,
            revision.Story,
            revision.Vision,
            values,
            channels);
    }

    public async Task<HomePageContentDto?> GetHomeContentAsync(CancellationToken cancellationToken)
    {
        var home = await dbContext.Set<HomePageContent>()
            .AsNoTracking()
            .Include(entity => entity.PublishedRevision)
            .Where(entity => !entity.IsArchived && entity.PublishedRevisionId != null)
            .OrderBy(entity => entity.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);
        if (home?.PublishedRevision is null)
        {
            return null;
        }

        var revision = home.PublishedRevision;
        var blocks = await dbContext.Set<HomeContentBlockRevision>()
            .AsNoTracking()
            .Where(block => block.HomePageContentRevisionId == revision.Id)
            .OrderBy(block => block.DisplayOrder)
            .Select(block => new HomeContentBlockDto(
                block.BlockKind,
                block.Title,
                block.Description,
                block.DisplayOrder))
            .ToListAsync(cancellationToken);

        return new HomePageContentDto(revision.HeroHeadline, revision.HeroBody, blocks);
    }

    public async Task<LegalDocumentDto?> GetLegalDocumentByKindSlugAsync(
        string kindSlug,
        CancellationToken cancellationToken)
    {
        var kind = LegalDocumentKinds.FromSlug(kindSlug.Trim());
        if (kind is null)
        {
            return null;
        }

        var document = await dbContext.Set<LegalDocument>()
            .AsNoTracking()
            .Include(entity => entity.PublishedRevision)
            .Where(entity =>
                !entity.IsArchived
                && entity.IsPublished
                && entity.PublishedRevisionId != null
                && entity.Kind == kind)
            .SingleOrDefaultAsync(cancellationToken);
        if (document?.PublishedRevision is null)
        {
            return null;
        }

        var revision = document.PublishedRevision;
        var sections = await dbContext.Set<LegalDocumentSectionRevision>()
            .AsNoTracking()
            .Where(section => section.LegalDocumentRevisionId == revision.Id)
            .OrderBy(section => section.DisplayOrder)
            .ToListAsync(cancellationToken);
        var sectionIds = sections.Select(section => section.Id).ToArray();
        var paragraphs = await dbContext.Set<LegalDocumentParagraphRevision>()
            .AsNoTracking()
            .Where(paragraph => sectionIds.Contains(paragraph.LegalDocumentSectionRevisionId))
            .OrderBy(paragraph => paragraph.DisplayOrder)
            .ToListAsync(cancellationToken);
        var paragraphsBySection = paragraphs
            .GroupBy(paragraph => paragraph.LegalDocumentSectionRevisionId)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyList<string>)group.Select(paragraph => paragraph.Text).ToList());

        return new LegalDocumentDto(
            revision.Eyebrow,
            revision.Title,
            revision.Introduction,
            revision.LastUpdatedLabel,
            sections
                .Select(section => new LegalDocumentSectionDto(
                    section.Title,
                    paragraphsBySection.TryGetValue(section.Id, out var texts) ? texts : [],
                    section.DisplayOrder))
                .ToList());
    }

    public async Task<IReadOnlyList<DepartmentListItemDto>> ListDepartmentsAsync(
        CancellationToken cancellationToken)
    {
        var departments = await dbContext.Set<DepartmentPageContent>()
            .AsNoTracking()
            .Include(entity => entity.PublishedRevision)
            .Where(entity => !entity.IsArchived && entity.IsPublished && entity.PublishedRevisionId != null)
            .OrderBy(entity => entity.DisplayOrder)
            .ThenBy(entity => entity.Slug)
            .ToListAsync(cancellationToken);

        return departments
            .Select(department =>
            {
                var revision = department.PublishedRevision!;
                return new DepartmentListItemDto(
                    department.PublicRouteKey ?? department.Slug,
                    department.Slug,
                    revision.Name,
                    revision.Summary,
                    department.DisplayOrder);
            })
            .ToList();
    }

    public async Task<DepartmentDetailDto?> GetDepartmentBySlugAsync(
        string slug,
        CancellationToken cancellationToken)
    {
        var normalizedSlug = slug.Trim();
        var department = await dbContext.Set<DepartmentPageContent>()
            .AsNoTracking()
            .Include(entity => entity.PublishedRevision)
            .Where(entity =>
                !entity.IsArchived
                && entity.IsPublished
                && entity.PublishedRevisionId != null
                && entity.Slug == normalizedSlug)
            .SingleOrDefaultAsync(cancellationToken);
        if (department?.PublishedRevision is null)
        {
            return null;
        }

        var revision = department.PublishedRevision;
        var features = await dbContext.Set<DepartmentFeatureRevision>()
            .AsNoTracking()
            .Where(feature => feature.DepartmentRevisionId == revision.Id)
            .OrderBy(feature => feature.DisplayOrder)
            .Select(feature => new DepartmentFeatureDto(feature.Title, feature.Description, feature.DisplayOrder))
            .ToListAsync(cancellationToken);

        var services = await dbContext.Set<Service>()
            .AsNoTracking()
            .Include(service => service.PublishedRevision)
            .Where(service =>
                !service.IsArchived
                && service.IsPublished
                && service.PublishedRevisionId != null
                && service.DepartmentId == department.OrganizationDepartmentId)
            .OrderBy(service => service.DisplayOrder)
            .ThenBy(service => service.Slug)
            .ToListAsync(cancellationToken);

        return new DepartmentDetailDto(
            department.PublicRouteKey ?? department.Slug,
            department.Slug,
            revision.Name,
            revision.Summary,
            revision.Description,
            revision.Tagline,
            revision.ShortDescription,
            revision.ListingTitle,
            revision.ListingBody,
            revision.LeadershipParagraph,
            department.DisplayOrder,
            features,
            services
                .Select(service =>
                {
                    var published = service.PublishedRevision!;
                    return new DepartmentServiceDto(
                        service.Slug,
                        published.Title,
                        published.Description,
                        service.DisplayOrder);
                })
                .ToList());
    }

    public async Task<ContactPageDto?> GetContactPageAsync(CancellationToken cancellationToken)
    {
        var page = await dbContext.Set<ContactPageContent>()
            .AsNoTracking()
            .Include(entity => entity.PublishedRevision)
            .Where(entity => !entity.IsArchived && entity.PublishedRevisionId != null)
            .OrderBy(entity => entity.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);
        if (page?.PublishedRevision is null)
        {
            return null;
        }

        var sections = await dbContext.Set<ContactPageSectionRevision>()
            .AsNoTracking()
            .Where(section => section.ContactPageContentRevisionId == page.PublishedRevision.Id)
            .ToListAsync(cancellationToken);

        var hero = sections.SingleOrDefault(section => section.SectionKind == ContactPageSectionKinds.Hero);
        var servicePath = sections.SingleOrDefault(section => section.SectionKind == ContactPageSectionKinds.ServicePath);
        var careerPath = sections.SingleOrDefault(section => section.SectionKind == ContactPageSectionKinds.CareerPath);
        var generalMeeting = sections.SingleOrDefault(section => section.SectionKind == ContactPageSectionKinds.GeneralMeeting);
        if (hero is null || servicePath is null || careerPath is null || generalMeeting is null
            || string.IsNullOrWhiteSpace(servicePath.CtaLabel)
            || string.IsNullOrWhiteSpace(careerPath.CtaLabel)
            || string.IsNullOrWhiteSpace(generalMeeting.BookingTitle)
            || string.IsNullOrWhiteSpace(generalMeeting.BookingDescription))
        {
            return null;
        }

        var channels = await LoadPublishedContactChannelsAsync(cancellationToken);
        return new ContactPageDto(
            new ContactHeroDto(hero.Badge, hero.Title, hero.Subtitle),
            new ContactIntentPathDto(
                servicePath.Badge,
                servicePath.Title,
                servicePath.Subtitle,
                servicePath.CtaLabel!),
            new ContactIntentPathDto(
                careerPath.Badge,
                careerPath.Title,
                careerPath.Subtitle,
                careerPath.CtaLabel!),
            new ContactGeneralMeetingDto(
                generalMeeting.Badge,
                generalMeeting.Title,
                generalMeeting.Subtitle,
                generalMeeting.BookingTitle!,
                generalMeeting.BookingDescription!),
            channels);
    }

    private async Task<IReadOnlyList<SiteContactChannelDto>> LoadPublishedContactChannelsAsync(
        CancellationToken cancellationToken)
    {
        var channels = await dbContext.Set<ContactChannel>()
            .AsNoTracking()
            .Include(channel => channel.PublishedRevision)
            .Where(channel => !channel.IsArchived && channel.IsPublished && channel.PublishedRevisionId != null)
            .OrderBy(channel => channel.DisplayOrder)
            .ToListAsync(cancellationToken);

        return channels
            .Select(channel =>
            {
                var revision = channel.PublishedRevision!;
                return new SiteContactChannelDto(
                    revision.ChannelType,
                    revision.Label,
                    revision.Value,
                    revision.Url,
                    channel.DisplayOrder);
            })
            .ToList();
    }
}
