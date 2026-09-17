using A.Square.InternalSystem.Careers.Domain;
using A.Square.InternalSystem.Persistence;
using A.Square.InternalSystem.Services.Domain;
using A.Square.InternalSystem.Website.Content.Domain;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Website.Content.Infrastructure.Persistence.Seeding;

/// <summary>
/// Development-only seeder that publishes WP14 / a-square.org baseline website content
/// (site/home/contact/departments) plus sample services and career opportunities.
/// </summary>
public sealed class WebsitePublishedContentDevelopmentSeeder(
    InternalSystemDbContext dbContext,
    TimeProvider timeProvider)
{
    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        var now = timeProvider.GetUtcNow();
        if (now == default)
        {
            now = WebsitePublishedContentReferenceData.SeedTimestamp;
        }

        await SeedWebsiteAsync(now, cancellationToken);
        await SeedCareersAsync(now, cancellationToken);
        await SeedServicesAsync(now, cancellationToken);
    }

    private async Task SeedWebsiteAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        var alreadyPublished = await dbContext.Set<CompanyProfile>()
            .AnyAsync(
                profile =>
                    profile.Id == WebsitePublishedContentReferenceData.CompanyProfileId
                    && profile.IsPublished
                    && profile.PublishedRevisionId != null,
                cancellationToken);
        if (alreadyPublished)
        {
            return;
        }

        await EnsureCompanyRootAsync(now, cancellationToken);
        await EnsureHomeRootAsync(now, cancellationToken);
        await EnsureContactRootAsync(now, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);

        await EnsureCompanyGraphAsync(now, cancellationToken);
        await EnsureHomeGraphAsync(now, cancellationToken);
        await EnsureContactGraphAsync(now, cancellationToken);
        await EnsureDepartmentGraphsAsync(now, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);

        await PublishWebsiteAsync(now, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task SeedCareersAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        var firstCareerId = WebsitePublishedContentReferenceData.Careers[0].Id;
        if (await dbContext.Set<CareerOpportunity>().AnyAsync(
                opportunity => opportunity.Id == firstCareerId,
                cancellationToken))
        {
            return;
        }

        foreach (var seed in WebsitePublishedContentReferenceData.Careers)
        {
            dbContext.Set<CareerOpportunity>().Add(
                WebsitePublishedContentFactory.CreateCareerOpportunity(seed, now));
            dbContext.Set<OpportunitySkill>().AddRange(
                WebsitePublishedContentFactory.CreateCareerSkills(seed));
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task SeedServicesAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        var firstServiceId = WebsitePublishedContentReferenceData.Services[0].Id;
        var alreadyPublished = await dbContext.Set<Service>()
            .AnyAsync(
                service =>
                    service.Id == firstServiceId
                    && service.IsPublished
                    && service.PublishedRevisionId != null,
                cancellationToken);
        if (alreadyPublished)
        {
            return;
        }

        foreach (var seed in WebsitePublishedContentReferenceData.Services)
        {
            if (!await dbContext.Set<Service>().AnyAsync(entity => entity.Id == seed.Id, cancellationToken))
            {
                dbContext.Set<Service>().Add(WebsitePublishedContentFactory.CreateServiceRoot(seed, now));
            }
        }

        foreach (var seed in WebsitePublishedContentReferenceData.ServiceCatalogs)
        {
            if (!await dbContext.Set<ServiceCatalog>().AnyAsync(entity => entity.Id == seed.Id, cancellationToken))
            {
                dbContext.Set<ServiceCatalog>().Add(
                    WebsitePublishedContentFactory.CreateServiceCatalogRoot(seed, now));
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        foreach (var seed in WebsitePublishedContentReferenceData.Services)
        {
            if (!await dbContext.Set<ServiceRevision>().AnyAsync(
                    revision => revision.Id == seed.RevisionId,
                    cancellationToken))
            {
                dbContext.Set<ServiceRevision>().Add(
                    WebsitePublishedContentFactory.CreateServiceRevision(seed, now));
            }

            if (!await dbContext.Set<ServicePublicationEvent>().AnyAsync(
                    publication => publication.Id == seed.EventId,
                    cancellationToken))
            {
                dbContext.Set<ServicePublicationEvent>().Add(
                    WebsitePublishedContentFactory.CreateServiceEvent(seed, now));
            }
        }

        foreach (var seed in WebsitePublishedContentReferenceData.ServiceCatalogs)
        {
            if (!await dbContext.Set<ServiceCatalogRevision>().AnyAsync(
                    revision => revision.Id == seed.RevisionId,
                    cancellationToken))
            {
                dbContext.Set<ServiceCatalogRevision>().Add(
                    WebsitePublishedContentFactory.CreateServiceCatalogRevision(seed, now));
                dbContext.Set<ServiceCatalogEntry>().AddRange(
                    WebsitePublishedContentFactory.CreateServiceCatalogEntries(seed));
            }

            if (!await dbContext.Set<ServiceCatalogPublicationEvent>().AnyAsync(
                    publication => publication.Id == seed.EventId,
                    cancellationToken))
            {
                dbContext.Set<ServiceCatalogPublicationEvent>().Add(
                    WebsitePublishedContentFactory.CreateServiceCatalogEvent(seed, now));
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        foreach (var seed in WebsitePublishedContentReferenceData.Services)
        {
            var service = await dbContext.Set<Service>()
                .SingleAsync(entity => entity.Id == seed.Id, cancellationToken);
            service.Title = seed.Title;
            service.Description = seed.Description;
            service.Slug = seed.Slug;
            service.DisplayOrder = seed.DisplayOrder;
            service.IsPublished = true;
            service.IsArchived = false;
            service.PublishedRevisionId = seed.RevisionId;
            service.PublishedEventId = seed.EventId;
            service.UpdatedAt = now;
        }

        foreach (var seed in WebsitePublishedContentReferenceData.ServiceCatalogs)
        {
            var catalog = await dbContext.Set<ServiceCatalog>()
                .SingleAsync(entity => entity.Id == seed.Id, cancellationToken);
            catalog.IsArchived = false;
            catalog.PublishedRevisionId = seed.RevisionId;
            catalog.PublishedEventId = seed.EventId;
            catalog.UpdatedAt = now;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task EnsureCompanyRootAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        var profile = await dbContext.Set<CompanyProfile>()
            .SingleOrDefaultAsync(
                entity => entity.Id == WebsitePublishedContentReferenceData.CompanyProfileId,
                cancellationToken);
        if (profile is not null)
        {
            return;
        }

        profile = WebsitePublishedContentFactory.CreateCompanyProfileRoot(now);
        dbContext.Set<CompanyProfile>().Add(profile);
    }

    private async Task EnsureHomeRootAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (await dbContext.Set<HomePageContent>().AnyAsync(
                entity => entity.Id == WebsitePublishedContentReferenceData.HomePageContentId,
                cancellationToken))
        {
            return;
        }

        dbContext.Set<HomePageContent>().Add(WebsitePublishedContentFactory.CreateHomeRoot(now));
    }

    private async Task EnsureContactRootAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (await dbContext.Set<ContactPageContent>().AnyAsync(
                entity => entity.Id == WebsitePublishedContentReferenceData.ContactPageContentId,
                cancellationToken))
        {
            return;
        }

        dbContext.Set<ContactPageContent>().Add(WebsitePublishedContentFactory.CreateContactRoot(now));
    }

    private async Task EnsureCompanyGraphAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (!await dbContext.Set<CompanyProfileRevision>().AnyAsync(
                revision => revision.Id == WebsitePublishedContentReferenceData.CompanyProfileRevisionId,
                cancellationToken))
        {
            dbContext.Set<CompanyProfileRevision>().Add(
                WebsitePublishedContentFactory.CreateCompanyProfileRevision(now));
            dbContext.Set<CompanyValueRevision>().AddRange(
                WebsitePublishedContentFactory.CreateCompanyValues());
        }

        if (!await dbContext.Set<CompanyProfilePublicationEvent>().AnyAsync(
                publication => publication.Id == WebsitePublishedContentReferenceData.CompanyProfileEventId,
                cancellationToken))
        {
            dbContext.Set<CompanyProfilePublicationEvent>().Add(
                WebsitePublishedContentFactory.CreateCompanyProfileEvent(now));
        }

        if (!await dbContext.Set<ContactChannel>().AnyAsync(
                channel => channel.Id == WebsitePublishedContentReferenceData.EmailContactChannelId,
                cancellationToken))
        {
            dbContext.Set<ContactChannel>().Add(WebsitePublishedContentFactory.CreateEmailChannel(now));
        }

        if (!await dbContext.Set<ContactChannel>().AnyAsync(
                channel => channel.Id == WebsitePublishedContentReferenceData.InstagramContactChannelId,
                cancellationToken))
        {
            dbContext.Set<ContactChannel>().Add(WebsitePublishedContentFactory.CreateInstagramChannel(now));
        }

        if (!await dbContext.Set<ContactChannelRevision>().AnyAsync(
                revision => revision.Id == WebsitePublishedContentReferenceData.EmailRevisionId,
                cancellationToken))
        {
            dbContext.Set<ContactChannelRevision>().Add(
                WebsitePublishedContentFactory.CreateEmailRevision(now));
        }

        if (!await dbContext.Set<ContactChannelRevision>().AnyAsync(
                revision => revision.Id == WebsitePublishedContentReferenceData.InstagramRevisionId,
                cancellationToken))
        {
            dbContext.Set<ContactChannelRevision>().Add(
                WebsitePublishedContentFactory.CreateInstagramRevision(now));
        }

        if (!await dbContext.Set<ContactChannelPublicationEvent>().AnyAsync(
                publication => publication.Id == WebsitePublishedContentReferenceData.EmailEventId,
                cancellationToken))
        {
            dbContext.Set<ContactChannelPublicationEvent>().Add(
                WebsitePublishedContentFactory.CreateEmailEvent(now));
        }

        if (!await dbContext.Set<ContactChannelPublicationEvent>().AnyAsync(
                publication => publication.Id == WebsitePublishedContentReferenceData.InstagramEventId,
                cancellationToken))
        {
            dbContext.Set<ContactChannelPublicationEvent>().Add(
                WebsitePublishedContentFactory.CreateInstagramEvent(now));
        }
    }

    private async Task EnsureHomeGraphAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (!await dbContext.Set<HomePageContentRevision>().AnyAsync(
                revision => revision.Id == WebsitePublishedContentReferenceData.HomePageContentRevisionId,
                cancellationToken))
        {
            dbContext.Set<HomePageContentRevision>().Add(
                WebsitePublishedContentFactory.CreateHomeRevision(now));
            dbContext.Set<HomeContentBlockRevision>().AddRange(
                WebsitePublishedContentFactory.CreateHomeBlocks());
        }

        if (!await dbContext.Set<HomePagePublicationEvent>().AnyAsync(
                publication => publication.Id == WebsitePublishedContentReferenceData.HomePagePublishedEventId,
                cancellationToken))
        {
            dbContext.Set<HomePagePublicationEvent>().Add(
                WebsitePublishedContentFactory.CreateHomeEvent(now));
        }
    }

    private async Task EnsureContactGraphAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (!await dbContext.Set<ContactPageContentRevision>().AnyAsync(
                revision => revision.Id == WebsitePublishedContentReferenceData.ContactPageContentRevisionId,
                cancellationToken))
        {
            dbContext.Set<ContactPageContentRevision>().Add(
                WebsitePublishedContentFactory.CreateContactRevision(now));
            dbContext.Set<ContactPageSectionRevision>().AddRange(
                WebsitePublishedContentFactory.CreateContactSections());
        }

        if (!await dbContext.Set<ContactPagePublicationEvent>().AnyAsync(
                publication => publication.Id == WebsitePublishedContentReferenceData.ContactPagePublishedEventId,
                cancellationToken))
        {
            dbContext.Set<ContactPagePublicationEvent>().Add(
                WebsitePublishedContentFactory.CreateContactEvent(now));
        }
    }

    private async Task EnsureDepartmentGraphsAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        foreach (var seed in WebsitePublishedContentReferenceData.Departments)
        {
            if (!await dbContext.Set<DepartmentPageContent>().AnyAsync(
                    entity => entity.Id == seed.Id,
                    cancellationToken))
            {
                continue;
            }

            if (!await dbContext.Set<DepartmentRevision>().AnyAsync(
                    revision => revision.Id == seed.RevisionId,
                    cancellationToken))
            {
                dbContext.Set<DepartmentRevision>().Add(
                    WebsitePublishedContentFactory.CreateDepartmentRevision(seed, now));
                dbContext.Set<DepartmentFeatureRevision>().AddRange(
                    WebsitePublishedContentFactory.CreateDepartmentFeatures(seed));
            }

            if (!await dbContext.Set<DepartmentPublicationEvent>().AnyAsync(
                    publication => publication.Id == seed.EventId,
                    cancellationToken))
            {
                dbContext.Set<DepartmentPublicationEvent>().Add(
                    WebsitePublishedContentFactory.CreateDepartmentEvent(seed, now));
            }
        }
    }

    private async Task PublishWebsiteAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        var profile = await dbContext.Set<CompanyProfile>()
            .SingleAsync(
                entity => entity.Id == WebsitePublishedContentReferenceData.CompanyProfileId,
                cancellationToken);
        profile.Name = WebsitePublishedContentReferenceData.CompanyName;
        profile.Tagline = WebsitePublishedContentReferenceData.CompanyTagline;
        profile.Definition = WebsitePublishedContentReferenceData.CompanyDefinition;
        profile.Story = WebsitePublishedContentReferenceData.CompanyStory;
        profile.Mission = WebsitePublishedContentReferenceData.LegacyMission;
        profile.Vision = WebsitePublishedContentReferenceData.CompanyVision;
        profile.IsPublished = true;
        profile.IsArchived = false;
        profile.PublishedRevisionId = WebsitePublishedContentReferenceData.CompanyProfileRevisionId;
        profile.PublishedEventId = WebsitePublishedContentReferenceData.CompanyProfileEventId;
        profile.UpdatedAt = now;

        var email = await dbContext.Set<ContactChannel>()
            .SingleAsync(
                entity => entity.Id == WebsitePublishedContentReferenceData.EmailContactChannelId,
                cancellationToken);
        email.IsPublished = true;
        email.PublishedRevisionId = WebsitePublishedContentReferenceData.EmailRevisionId;
        email.PublishedEventId = WebsitePublishedContentReferenceData.EmailEventId;
        email.UpdatedAt = now;

        var instagram = await dbContext.Set<ContactChannel>()
            .SingleAsync(
                entity => entity.Id == WebsitePublishedContentReferenceData.InstagramContactChannelId,
                cancellationToken);
        instagram.IsPublished = true;
        instagram.PublishedRevisionId = WebsitePublishedContentReferenceData.InstagramRevisionId;
        instagram.PublishedEventId = WebsitePublishedContentReferenceData.InstagramEventId;
        instagram.UpdatedAt = now;

        var home = await dbContext.Set<HomePageContent>()
            .SingleAsync(
                entity => entity.Id == WebsitePublishedContentReferenceData.HomePageContentId,
                cancellationToken);
        home.IsArchived = false;
        home.PublishedRevisionId = WebsitePublishedContentReferenceData.HomePageContentRevisionId;
        home.PublishedEventId = WebsitePublishedContentReferenceData.HomePagePublishedEventId;
        home.UpdatedAt = now;

        var contact = await dbContext.Set<ContactPageContent>()
            .SingleAsync(
                entity => entity.Id == WebsitePublishedContentReferenceData.ContactPageContentId,
                cancellationToken);
        contact.IsArchived = false;
        contact.PublishedRevisionId = WebsitePublishedContentReferenceData.ContactPageContentRevisionId;
        contact.PublishedEventId = WebsitePublishedContentReferenceData.ContactPagePublishedEventId;
        contact.UpdatedAt = now;

        foreach (var seed in WebsitePublishedContentReferenceData.Departments)
        {
            var department = await dbContext.Set<DepartmentPageContent>()
                .SingleOrDefaultAsync(entity => entity.Id == seed.Id, cancellationToken);
            if (department is null)
            {
                continue;
            }

            department.Name = seed.Name;
            department.Summary = seed.Summary;
            department.Description = seed.Description;
            department.PublicRouteKey = seed.PublicRouteKey;
            department.DisplayOrder = seed.DisplayOrder;
            department.IsPublished = true;
            department.IsArchived = false;
            department.PublishedRevisionId = seed.RevisionId;
            department.PublishedEventId = seed.EventId;
            department.UpdatedAt = now;
        }
    }
}
