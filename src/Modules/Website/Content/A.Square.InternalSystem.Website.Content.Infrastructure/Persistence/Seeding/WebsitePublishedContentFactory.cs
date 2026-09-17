using System.Security.Cryptography;
using System.Text;
using A.Square.InternalSystem.Careers.Domain;
using A.Square.InternalSystem.Services.Domain;
using A.Square.InternalSystem.Website.Content.Domain;

namespace A.Square.InternalSystem.Website.Content.Infrastructure.Persistence.Seeding;

internal static class WebsitePublishedContentFactory
{
    public static CompanyProfile CreateCompanyProfileRoot(DateTimeOffset now) =>
        new()
        {
            Id = WebsitePublishedContentReferenceData.CompanyProfileId,
            Name = WebsitePublishedContentReferenceData.CompanyName,
            Tagline = WebsitePublishedContentReferenceData.CompanyTagline,
            Definition = WebsitePublishedContentReferenceData.CompanyDefinition,
            Story = WebsitePublishedContentReferenceData.CompanyStory,
            Mission = WebsitePublishedContentReferenceData.LegacyMission,
            Vision = WebsitePublishedContentReferenceData.CompanyVision,
            IsPublished = false,
            IsArchived = false,
            CreatedAt = now,
            UpdatedAt = now,
        };

    public static CompanyProfileRevision CreateCompanyProfileRevision(DateTimeOffset now) =>
        new()
        {
            Id = WebsitePublishedContentReferenceData.CompanyProfileRevisionId,
            CompanyProfileId = WebsitePublishedContentReferenceData.CompanyProfileId,
            SchemaVersion = 1,
            ContentChecksum = Sha256Hex(
                WebsitePublishedContentReferenceData.CompanyName,
                WebsitePublishedContentReferenceData.CompanyTagline,
                WebsitePublishedContentReferenceData.CompanyDefinition,
                WebsitePublishedContentReferenceData.CompanyStory,
                WebsitePublishedContentReferenceData.CompanyVision),
            Name = WebsitePublishedContentReferenceData.CompanyName,
            Tagline = WebsitePublishedContentReferenceData.CompanyTagline,
            Definition = WebsitePublishedContentReferenceData.CompanyDefinition,
            Story = WebsitePublishedContentReferenceData.CompanyStory,
            Vision = WebsitePublishedContentReferenceData.CompanyVision,
            CreatedAt = now,
        };

    public static IEnumerable<CompanyValueRevision> CreateCompanyValues() =>
        WebsitePublishedContentReferenceData.Values.Select(value => new CompanyValueRevision
        {
            Id = value.Id,
            CompanyProfileRevisionId = WebsitePublishedContentReferenceData.CompanyProfileRevisionId,
            Title = value.Title,
            Description = value.Description,
            DisplayOrder = value.DisplayOrder,
        });

    public static CompanyProfilePublicationEvent CreateCompanyProfileEvent(DateTimeOffset now) =>
        new()
        {
            Id = WebsitePublishedContentReferenceData.CompanyProfileEventId,
            CompanyProfileId = WebsitePublishedContentReferenceData.CompanyProfileId,
            CompanyProfileRevisionId = WebsitePublishedContentReferenceData.CompanyProfileRevisionId,
            ActorKind = PublicationActorKinds.SystemBaseline,
            SystemActorCode = PublicationActorCodes.Wp14BaselineMigration,
            BaselineId = ContentBaselineIds.Wp14ApprovedV1,
            BaselinePayloadSha256 = WebsitePublishedContentReferenceData.BaselinePayloadSha256,
            CorrelationId = WebsitePublishedContentReferenceData.CorrelationId,
            PublishedAt = now,
        };

    public static HomePageContent CreateHomeRoot(DateTimeOffset now) =>
        new()
        {
            Id = WebsitePublishedContentReferenceData.HomePageContentId,
            SingletonKey = 1,
            IsArchived = false,
            CreatedAt = now,
            UpdatedAt = now,
        };

    public static HomePageContentRevision CreateHomeRevision(DateTimeOffset now) =>
        new()
        {
            Id = WebsitePublishedContentReferenceData.HomePageContentRevisionId,
            HomePageContentId = WebsitePublishedContentReferenceData.HomePageContentId,
            SchemaVersion = 1,
            ContentChecksum = Sha256Hex(
                WebsitePublishedContentReferenceData.CompanyTagline,
                WebsitePublishedContentReferenceData.CompanyDefinition),
            HeroHeadline = WebsitePublishedContentReferenceData.CompanyTagline,
            HeroBody = WebsitePublishedContentReferenceData.CompanyDefinition,
            CreatedAt = now,
        };

    public static IEnumerable<HomeContentBlockRevision> CreateHomeBlocks() =>
        WebsitePublishedContentReferenceData.HomeBlocks.Select(block => new HomeContentBlockRevision
        {
            Id = block.Id,
            HomePageContentRevisionId = WebsitePublishedContentReferenceData.HomePageContentRevisionId,
            BlockKind = block.Kind,
            Title = block.Title,
            Description = block.Description,
            DisplayOrder = block.DisplayOrder,
        });

    public static HomePagePublicationEvent CreateHomeEvent(DateTimeOffset now) =>
        new()
        {
            Id = WebsitePublishedContentReferenceData.HomePagePublishedEventId,
            HomePageContentId = WebsitePublishedContentReferenceData.HomePageContentId,
            HomePageContentRevisionId = WebsitePublishedContentReferenceData.HomePageContentRevisionId,
            ActorKind = PublicationActorKinds.SystemBaseline,
            SystemActorCode = PublicationActorCodes.Wp14BaselineMigration,
            BaselineId = ContentBaselineIds.Wp14ApprovedV1,
            BaselinePayloadSha256 = WebsitePublishedContentReferenceData.BaselinePayloadSha256,
            CorrelationId = WebsitePublishedContentReferenceData.CorrelationId,
            PublishedAt = now,
        };

    public static ContactPageContent CreateContactRoot(DateTimeOffset now) =>
        new()
        {
            Id = WebsitePublishedContentReferenceData.ContactPageContentId,
            SingletonKey = 1,
            IsArchived = false,
            CreatedAt = now,
            UpdatedAt = now,
        };

    public static ContactPageContentRevision CreateContactRevision(DateTimeOffset now) =>
        new()
        {
            Id = WebsitePublishedContentReferenceData.ContactPageContentRevisionId,
            ContactPageContentId = WebsitePublishedContentReferenceData.ContactPageContentId,
            SchemaVersion = 1,
            ContentChecksum = Sha256Hex("contact-page", "wp14"),
            CreatedAt = now,
        };

    public static IEnumerable<ContactPageSectionRevision> CreateContactSections() =>
    [
        new()
        {
            Id = WebsitePublishedContentReferenceData.ContactHeroSectionId,
            ContactPageContentRevisionId = WebsitePublishedContentReferenceData.ContactPageContentRevisionId,
            SectionKind = ContactPageSectionKinds.Hero,
            Badge = "Get in Touch",
            Title = "Choose how to reach A Square",
            Subtitle =
                "Request a service from a department, apply through Careers, or schedule a general meeting. This page routes you to the right place.",
            DisplayOrder = 0,
        },
        new()
        {
            Id = WebsitePublishedContentReferenceData.ContactServicePathSectionId,
            ContactPageContentRevisionId = WebsitePublishedContentReferenceData.ContactPageContentRevisionId,
            SectionKind = ContactPageSectionKinds.ServicePath,
            Badge = "Services",
            Title = "Request a Service",
            Subtitle = "Pick a department to open its service request. The submission form will live there.",
            CtaLabel = "Request a service",
            DisplayOrder = 1,
        },
        new()
        {
            Id = WebsitePublishedContentReferenceData.ContactCareerPathSectionId,
            ContactPageContentRevisionId = WebsitePublishedContentReferenceData.ContactPageContentRevisionId,
            SectionKind = ContactPageSectionKinds.CareerPath,
            Badge = "Careers",
            Title = "Apply to a Career",
            Subtitle = "This is not the application form. See listed openings and choose a career to apply.",
            CtaLabel = "Go to Careers",
            DisplayOrder = 2,
        },
        new()
        {
            Id = WebsitePublishedContentReferenceData.ContactGeneralMeetingSectionId,
            ContactPageContentRevisionId = WebsitePublishedContentReferenceData.ContactPageContentRevisionId,
            SectionKind = ContactPageSectionKinds.GeneralMeeting,
            Badge = "General meetings",
            Title = "Schedule a general meeting",
            Subtitle =
                "For introductions, partnerships, or questions that are not a department service request and not a job application.",
            BookingTitle = "Schedule a general meeting",
            BookingDescription =
                "Pick a weekday, choose a time, then confirm via email. This calendar is only for general meetings.",
            DisplayOrder = 3,
        },
    ];

    public static ContactPagePublicationEvent CreateContactEvent(DateTimeOffset now) =>
        new()
        {
            Id = WebsitePublishedContentReferenceData.ContactPagePublishedEventId,
            ContactPageContentId = WebsitePublishedContentReferenceData.ContactPageContentId,
            ContactPageContentRevisionId = WebsitePublishedContentReferenceData.ContactPageContentRevisionId,
            ActorKind = PublicationActorKinds.SystemBaseline,
            SystemActorCode = PublicationActorCodes.Wp14BaselineMigration,
            BaselineId = ContentBaselineIds.Wp14ApprovedV1,
            BaselinePayloadSha256 = WebsitePublishedContentReferenceData.BaselinePayloadSha256,
            CorrelationId = WebsitePublishedContentReferenceData.CorrelationId,
            PublishedAt = now,
        };

    public static ContactChannel CreateEmailChannel(DateTimeOffset now) =>
        new()
        {
            Id = WebsitePublishedContentReferenceData.EmailContactChannelId,
            CompanyProfileId = WebsitePublishedContentReferenceData.CompanyProfileId,
            CanonicalChannelKey = ContactChannelCanonicalKeys.Email,
            ChannelType = ContactChannelTypes.Email,
            Label = "Email",
            Value = WebsitePublishedContentReferenceData.OfficialEmail,
            Url = WebsitePublishedContentReferenceData.OfficialEmailMailto,
            IsPublished = false,
            DisplayOrder = 0,
            IsArchived = false,
            CreatedAt = now,
            UpdatedAt = now,
        };

    public static ContactChannelRevision CreateEmailRevision(DateTimeOffset now) =>
        new()
        {
            Id = WebsitePublishedContentReferenceData.EmailRevisionId,
            ContactChannelId = WebsitePublishedContentReferenceData.EmailContactChannelId,
            SchemaVersion = 1,
            ContentChecksum = Sha256Hex(
                ContactChannelTypes.Email,
                WebsitePublishedContentReferenceData.OfficialEmail,
                WebsitePublishedContentReferenceData.OfficialEmailMailto),
            ChannelType = ContactChannelTypes.Email,
            Label = "Email",
            Value = WebsitePublishedContentReferenceData.OfficialEmail,
            Url = WebsitePublishedContentReferenceData.OfficialEmailMailto,
            CreatedAt = now,
        };

    public static ContactChannelPublicationEvent CreateEmailEvent(DateTimeOffset now) =>
        new()
        {
            Id = WebsitePublishedContentReferenceData.EmailEventId,
            ContactChannelId = WebsitePublishedContentReferenceData.EmailContactChannelId,
            ContactChannelRevisionId = WebsitePublishedContentReferenceData.EmailRevisionId,
            ActorKind = PublicationActorKinds.SystemBaseline,
            SystemActorCode = PublicationActorCodes.Wp14BaselineMigration,
            BaselineId = ContentBaselineIds.Wp14ApprovedV1,
            BaselinePayloadSha256 = WebsitePublishedContentReferenceData.BaselinePayloadSha256,
            CorrelationId = WebsitePublishedContentReferenceData.CorrelationId,
            PublishedAt = now,
        };

    public static ContactChannel CreateInstagramChannel(DateTimeOffset now) =>
        new()
        {
            Id = WebsitePublishedContentReferenceData.InstagramContactChannelId,
            CompanyProfileId = WebsitePublishedContentReferenceData.CompanyProfileId,
            CanonicalChannelKey = ContactChannelCanonicalKeys.Instagram,
            ChannelType = ContactChannelTypes.Social,
            Label = "Instagram",
            Value = WebsitePublishedContentReferenceData.InstagramHandle,
            Url = WebsitePublishedContentReferenceData.InstagramUrl,
            IsPublished = false,
            DisplayOrder = 1,
            IsArchived = false,
            CreatedAt = now,
            UpdatedAt = now,
        };

    public static ContactChannelRevision CreateInstagramRevision(DateTimeOffset now) =>
        new()
        {
            Id = WebsitePublishedContentReferenceData.InstagramRevisionId,
            ContactChannelId = WebsitePublishedContentReferenceData.InstagramContactChannelId,
            SchemaVersion = 1,
            ContentChecksum = Sha256Hex(
                ContactChannelTypes.Social,
                WebsitePublishedContentReferenceData.InstagramHandle,
                WebsitePublishedContentReferenceData.InstagramUrl),
            ChannelType = ContactChannelTypes.Social,
            Label = "Instagram",
            Value = WebsitePublishedContentReferenceData.InstagramHandle,
            Url = WebsitePublishedContentReferenceData.InstagramUrl,
            CreatedAt = now,
        };

    public static ContactChannelPublicationEvent CreateInstagramEvent(DateTimeOffset now) =>
        new()
        {
            Id = WebsitePublishedContentReferenceData.InstagramEventId,
            ContactChannelId = WebsitePublishedContentReferenceData.InstagramContactChannelId,
            ContactChannelRevisionId = WebsitePublishedContentReferenceData.InstagramRevisionId,
            ActorKind = PublicationActorKinds.SystemBaseline,
            SystemActorCode = PublicationActorCodes.Wp14BaselineMigration,
            BaselineId = ContentBaselineIds.Wp14ApprovedV1,
            BaselinePayloadSha256 = WebsitePublishedContentReferenceData.BaselinePayloadSha256,
            CorrelationId = WebsitePublishedContentReferenceData.CorrelationId,
            PublishedAt = now,
        };

    public static DepartmentRevision CreateDepartmentRevision(
        WebsitePublishedContentReferenceData.DepartmentSeed seed,
        DateTimeOffset now) =>
        new()
        {
            Id = seed.RevisionId,
            DepartmentId = seed.Id,
            SchemaVersion = 1,
            ContentChecksum = Sha256Hex(seed.Name, seed.Summary, seed.Description, seed.Tagline),
            Name = seed.Name,
            Summary = seed.Summary,
            Description = seed.Description,
            Tagline = seed.Tagline,
            ShortDescription = seed.Summary,
            ListingTitle = seed.ListingTitle,
            ListingBody = seed.ListingBody,
            LeadershipParagraph = WebsitePublishedContentReferenceData.LeadershipParagraph,
            CreatedAt = now,
        };

    public static IEnumerable<DepartmentFeatureRevision> CreateDepartmentFeatures(
        WebsitePublishedContentReferenceData.DepartmentSeed seed) =>
        seed.Features.Select(feature => new DepartmentFeatureRevision
        {
            Id = feature.Id,
            DepartmentRevisionId = seed.RevisionId,
            Title = feature.Title,
            DisplayOrder = feature.DisplayOrder,
        });

    public static DepartmentPublicationEvent CreateDepartmentEvent(
        WebsitePublishedContentReferenceData.DepartmentSeed seed,
        DateTimeOffset now) =>
        new()
        {
            Id = seed.EventId,
            DepartmentId = seed.Id,
            DepartmentRevisionId = seed.RevisionId,
            ActorKind = PublicationActorKinds.SystemBaseline,
            SystemActorCode = PublicationActorCodes.Wp14BaselineMigration,
            BaselineId = ContentBaselineIds.Wp14ApprovedV1,
            BaselinePayloadSha256 = WebsitePublishedContentReferenceData.BaselinePayloadSha256,
            CorrelationId = WebsitePublishedContentReferenceData.CorrelationId,
            PublishedAt = now,
        };

    public static Service CreateServiceRoot(
        WebsitePublishedContentReferenceData.ServiceSeed seed,
        DateTimeOffset now) =>
        new()
        {
            Id = seed.Id,
            DepartmentId = seed.OrganizationDepartmentId,
            Slug = seed.Slug,
            Title = seed.Title,
            Description = seed.Description,
            IsPublished = false,
            DisplayOrder = seed.DisplayOrder,
            IsArchived = false,
            CreatedAt = now,
            UpdatedAt = now,
        };

    public static ServiceRevision CreateServiceRevision(
        WebsitePublishedContentReferenceData.ServiceSeed seed,
        DateTimeOffset now) =>
        new()
        {
            Id = seed.RevisionId,
            ServiceId = seed.Id,
            SchemaVersion = 1,
            ContentChecksum = Sha256Hex(seed.Title, seed.Description),
            Title = seed.Title,
            Description = seed.Description,
            CreatedAt = now,
        };

    public static ServiceCatalog CreateServiceCatalogRoot(
        WebsitePublishedContentReferenceData.ServiceCatalogSeed seed,
        DateTimeOffset now) =>
        new()
        {
            Id = seed.Id,
            DepartmentId = seed.OrganizationDepartmentId,
            IsArchived = false,
            CreatedAt = now,
            UpdatedAt = now,
        };

    public static ServiceCatalogRevision CreateServiceCatalogRevision(
        WebsitePublishedContentReferenceData.ServiceCatalogSeed seed,
        DateTimeOffset now) =>
        new()
        {
            Id = seed.RevisionId,
            ServiceCatalogId = seed.Id,
            DepartmentId = seed.OrganizationDepartmentId,
            SchemaVersion = 1,
            ContentChecksum = Sha256Hex(seed.Id.ToString("D"), seed.OrganizationDepartmentId.ToString("D")),
            CreatedAt = now,
        };

    public static IEnumerable<ServiceCatalogEntry> CreateServiceCatalogEntries(
        WebsitePublishedContentReferenceData.ServiceCatalogSeed seed) =>
        seed.ServiceIds.Select((serviceId, index) => new ServiceCatalogEntry
        {
            Id = seed.EntryIds[index],
            ServiceCatalogRevisionId = seed.RevisionId,
            DepartmentId = seed.OrganizationDepartmentId,
            ServiceId = serviceId,
            DisplayOrder = index,
        });

    public static ServicePublicationEvent CreateServiceEvent(
        WebsitePublishedContentReferenceData.ServiceSeed seed,
        DateTimeOffset now) =>
        new()
        {
            Id = seed.EventId,
            ServiceId = seed.Id,
            ServiceRevisionId = seed.RevisionId,
            ActorKind = PublicationActorKinds.SystemBaseline,
            SystemActorCode = PublicationActorCodes.Wp14BaselineMigration,
            BaselineId = ContentBaselineIds.Wp14ApprovedV1,
            BaselinePayloadSha256 = WebsitePublishedContentReferenceData.BaselinePayloadSha256,
            CorrelationId = WebsitePublishedContentReferenceData.CorrelationId,
            PublishedAt = now,
        };

    public static ServiceCatalogPublicationEvent CreateServiceCatalogEvent(
        WebsitePublishedContentReferenceData.ServiceCatalogSeed seed,
        DateTimeOffset now) =>
        new()
        {
            Id = seed.EventId,
            ServiceCatalogId = seed.Id,
            ServiceCatalogRevisionId = seed.RevisionId,
            ActorKind = PublicationActorKinds.SystemBaseline,
            SystemActorCode = PublicationActorCodes.Wp14BaselineMigration,
            BaselineId = ContentBaselineIds.Wp14ApprovedV1,
            BaselinePayloadSha256 = WebsitePublishedContentReferenceData.BaselinePayloadSha256,
            CorrelationId = WebsitePublishedContentReferenceData.CorrelationId,
            PublishedAt = now,
        };

    public static CareerOpportunity CreateCareerOpportunity(
        WebsitePublishedContentReferenceData.CareerOpportunitySeed seed,
        DateTimeOffset now) =>
        new()
        {
            Id = seed.Id,
            DepartmentId = seed.OrganizationDepartmentId,
            Title = seed.Title,
            Slug = seed.Slug,
            Summary = seed.Summary,
            Description = seed.Description,
            EngagementType = seed.EngagementType,
            Status = CareerOpportunityStatuses.Open,
            PublishedAt = now,
            Deadline = null,
            DisplayOrder = seed.DisplayOrder,
            CreatedAt = now,
            UpdatedAt = now,
        };

    public static IEnumerable<OpportunitySkill> CreateCareerSkills(
        WebsitePublishedContentReferenceData.CareerOpportunitySeed seed) =>
        seed.Skills.Select(skill => new OpportunitySkill
        {
            Id = skill.Id,
            OpportunityId = seed.Id,
            SkillName = skill.SkillName,
            DisplayOrder = skill.DisplayOrder,
        });

    public static string Sha256Hex(params string[] parts)
    {
        var payload = string.Join('\n', parts);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload))).ToLowerInvariant();
    }
}
