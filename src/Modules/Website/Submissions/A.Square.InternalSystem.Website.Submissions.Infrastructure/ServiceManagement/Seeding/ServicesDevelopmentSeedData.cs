using A.Square.InternalSystem.Domain.Abstractions;

namespace A.Square.InternalSystem.Website.Submissions.Infrastructure.ServiceManagement.Seeding;

/// <summary>
/// Fixed GUIDs and a-square.org / WP14 baseline service copy for Development seeding of the
/// Services-owned tables. Moved from the Website.Cms development seeder so Cms no longer writes Services.
/// </summary>
internal static class ServicesDevelopmentSeedData
{
    public static readonly DateTimeOffset SeedTimestamp =
        new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public static readonly Guid CorrelationId =
        Guid.Parse("66666666-6666-6666-6666-666666666601");

    // Baseline identifiers stamped on the seeded publication events. They mirror the values the
    // Website.Cms baseline seeder used (ContentBaselineIds / PublicationActorCodes /
    // WebsitePublishedContentReferenceData.BaselinePayloadSha256) so seeded rows are unchanged.
    public const string BaselineId = "wp14-approved-v1";

    public const string SystemActorCode = "wp14-baseline-migration";

    public const string BaselinePayloadSha256 =
        "6d0849ecf92b637a6a854d61a17596949c25d18c087495718c5e25e8d2a13360";

    public static readonly Guid ItServiceCatalogId =
        Guid.Parse("44444444-4444-4444-4444-444444444411");

    public static readonly Guid EventsServiceCatalogId =
        Guid.Parse("44444444-4444-4444-4444-444444444412");

    public static readonly Guid MarketingServiceCatalogId =
        Guid.Parse("44444444-4444-4444-4444-444444444413");

    public static readonly Guid ItServiceCatalogRevisionId =
        Guid.Parse("55555555-5555-5555-5555-555555557001");

    public static readonly Guid ItServiceCatalogEventId =
        Guid.Parse("55555555-5555-5555-5555-555555557091");

    public static readonly Guid EventsServiceCatalogRevisionId =
        Guid.Parse("55555555-5555-5555-5555-555555557101");

    public static readonly Guid EventsServiceCatalogEventId =
        Guid.Parse("55555555-5555-5555-5555-555555557191");

    public static readonly Guid MarketingServiceCatalogRevisionId =
        Guid.Parse("55555555-5555-5555-5555-555555557201");

    public static readonly Guid MarketingServiceCatalogEventId =
        Guid.Parse("55555555-5555-5555-5555-555555557291");

    public static readonly ServiceSeed[] Services =
    [
        new(Guid.Parse("22222222-2222-2222-2222-222222222101"), Guid.Parse("55555555-5555-5555-5555-555555554001"), Guid.Parse("55555555-5555-5555-5555-555555554101"), WellKnownDepartmentIds.ItSolutions, "web-and-mobile-development", "Web & Mobile Development", "High-performance web and mobile platforms engineered with Next.js, React, and TypeScript.", 0),
        new(Guid.Parse("22222222-2222-2222-2222-222222222102"), Guid.Parse("55555555-5555-5555-5555-555555554002"), Guid.Parse("55555555-5555-5555-5555-555555554102"), WellKnownDepartmentIds.ItSolutions, "software-engineering", "Software Engineering", "Modern dashboards, backend services, and scalable database architectures built for reliable performance.", 1),
        new(Guid.Parse("22222222-2222-2222-2222-222222222103"), Guid.Parse("55555555-5555-5555-5555-555555554003"), Guid.Parse("55555555-5555-5555-5555-555555554103"), WellKnownDepartmentIds.ItSolutions, "ui-ux-and-product-design", "UI/UX & Product Design", "Intuitive interface designs, wireframes, and interactive prototypes built by talented student designers.", 2),
        new(Guid.Parse("22222222-2222-2222-2222-222222222104"), Guid.Parse("55555555-5555-5555-5555-555555554004"), Guid.Parse("55555555-5555-5555-5555-555555554104"), WellKnownDepartmentIds.ItSolutions, "technical-solutions", "Technical Solutions", "API integrations, workflow automations, and cloud system optimizations tailored for startups and businesses.", 3),
        new(Guid.Parse("22222222-2222-2222-2222-222222222105"), Guid.Parse("55555555-5555-5555-5555-555555554005"), Guid.Parse("55555555-5555-5555-5555-555555554105"), WellKnownDepartmentIds.ItSolutions, "digital-transformation", "Digital Transformation", "Guiding traditional organizations into modern automated workflows and agile technological frameworks.", 4),
        new(Guid.Parse("22222222-2222-2222-2222-222222222106"), Guid.Parse("55555555-5555-5555-5555-555555554006"), Guid.Parse("55555555-5555-5555-5555-555555554106"), WellKnownDepartmentIds.ItSolutions, "security-and-code-audits", "Security & Code Audits", "Rigorous code reviews, security testing, and performance optimization for web and software systems.", 5),
        new(Guid.Parse("22222222-2222-2222-2222-222222222201"), Guid.Parse("55555555-5555-5555-5555-555555554007"), Guid.Parse("55555555-5555-5555-5555-555555554107"), WellKnownDepartmentIds.Events, "corporate-and-campus-events", "Corporate & Campus Events", "University summits, corporate galas, hackathons, and interdisciplinary student competitions.", 0),
        new(Guid.Parse("22222222-2222-2222-2222-222222222202"), Guid.Parse("55555555-5555-5555-5555-555555554008"), Guid.Parse("55555555-5555-5555-5555-555555554108"), WellKnownDepartmentIds.Events, "conferences-and-expos", "Conferences & Expos", "Large-scale industry conventions featuring multi-stage production, guest speakers, and sponsor booths.", 1),
        new(Guid.Parse("22222222-2222-2222-2222-222222222203"), Guid.Parse("55555555-5555-5555-5555-555555554009"), Guid.Parse("55555555-5555-5555-5555-555555554109"), WellKnownDepartmentIds.Events, "workshops-and-masterclasses", "Workshops & Masterclasses", "Hands-on professional development sessions and technical training workshops.", 2),
        new(Guid.Parse("22222222-2222-2222-2222-222222222204"), Guid.Parse("55555555-5555-5555-5555-555555554010"), Guid.Parse("55555555-5555-5555-5555-555555554110"), WellKnownDepartmentIds.Events, "launch-events-and-unveilings", "Launch Events & Unveilings", "High-octane reveal events for new startup products, applications, and university initiatives.", 3),
        new(Guid.Parse("22222222-2222-2222-2222-222222222205"), Guid.Parse("55555555-5555-5555-5555-555555554011"), Guid.Parse("55555555-5555-5555-5555-555555554111"), WellKnownDepartmentIds.Events, "event-coordination-and-logistics", "Event Coordination & Logistics", "Venue management, audiovisual engineering, registration systems, and VIP reception services.", 4),
        new(Guid.Parse("22222222-2222-2222-2222-222222222206"), Guid.Parse("55555555-5555-5555-5555-555555554012"), Guid.Parse("55555555-5555-5555-5555-555555554112"), WellKnownDepartmentIds.Events, "stage-and-experiential-branding", "Stage & Experiential Branding", "Custom stage graphics, lighting setups, interactive photo displays, and attendee media kits.", 5),
        new(Guid.Parse("22222222-2222-2222-2222-222222222301"), Guid.Parse("55555555-5555-5555-5555-555555554013"), Guid.Parse("55555555-5555-5555-5555-555555554113"), WellKnownDepartmentIds.Marketing, "digital-growth-and-campaigns", "Digital Growth & Campaigns", "Performance marketing, targeted social ad campaigns, and conversion funnel optimization.", 0),
        new(Guid.Parse("22222222-2222-2222-2222-222222222302"), Guid.Parse("55555555-5555-5555-5555-555555554014"), Guid.Parse("55555555-5555-5555-5555-555555554114"), WellKnownDepartmentIds.Marketing, "social-media-management", "Social Media Management", "Strategic content planning, community engagement, and brand storytelling across major social platforms.", 1),
        new(Guid.Parse("22222222-2222-2222-2222-222222222303"), Guid.Parse("55555555-5555-5555-5555-555555554015"), Guid.Parse("55555555-5555-5555-5555-555555554115"), WellKnownDepartmentIds.Marketing, "branding-and-media-identity", "Branding & Media Identity", "Distinctive logo design, brand guidelines, architectural visual identity, and media asset production.", 2),
        new(Guid.Parse("22222222-2222-2222-2222-222222222304"), Guid.Parse("55555555-5555-5555-5555-555555554016"), Guid.Parse("55555555-5555-5555-5555-555555554116"), WellKnownDepartmentIds.Marketing, "content-creation-and-copywriting", "Content Creation & Copywriting", "High-quality editorial copy, video production, graphic design, and media storytelling.", 3),
        new(Guid.Parse("22222222-2222-2222-2222-222222222305"), Guid.Parse("55555555-5555-5555-5555-555555554017"), Guid.Parse("55555555-5555-5555-5555-555555554117"), WellKnownDepartmentIds.Marketing, "business-and-market-research", "Business & Market Research", "Comprehensive competitor analysis, consumer behavior trends, and actionable growth roadmaps.", 4),
        new(Guid.Parse("22222222-2222-2222-2222-222222222306"), Guid.Parse("55555555-5555-5555-5555-555555554018"), Guid.Parse("55555555-5555-5555-5555-555555554118"), WellKnownDepartmentIds.Marketing, "pr-and-brand-activations", "PR & Brand Activations", "Strategic outreach, press releases, and interactive brand launch campaigns.", 5),
    ];

    public static readonly ServiceCatalogSeed[] ServiceCatalogs =
    [
        new(
            ItServiceCatalogId,
            ItServiceCatalogRevisionId,
            ItServiceCatalogEventId,
            WellKnownDepartmentIds.ItSolutions,
            [
                Guid.Parse("22222222-2222-2222-2222-222222222101"),
                Guid.Parse("22222222-2222-2222-2222-222222222102"),
                Guid.Parse("22222222-2222-2222-2222-222222222103"),
                Guid.Parse("22222222-2222-2222-2222-222222222104"),
                Guid.Parse("22222222-2222-2222-2222-222222222105"),
                Guid.Parse("22222222-2222-2222-2222-222222222106"),
            ],
            [
                Guid.Parse("55555555-5555-5555-5555-555555557011"),
                Guid.Parse("55555555-5555-5555-5555-555555557012"),
                Guid.Parse("55555555-5555-5555-5555-555555557013"),
                Guid.Parse("55555555-5555-5555-5555-555555557014"),
                Guid.Parse("55555555-5555-5555-5555-555555557015"),
                Guid.Parse("55555555-5555-5555-5555-555555557016"),
            ]),
        new(
            EventsServiceCatalogId,
            EventsServiceCatalogRevisionId,
            EventsServiceCatalogEventId,
            WellKnownDepartmentIds.Events,
            [
                Guid.Parse("22222222-2222-2222-2222-222222222201"),
                Guid.Parse("22222222-2222-2222-2222-222222222202"),
                Guid.Parse("22222222-2222-2222-2222-222222222203"),
                Guid.Parse("22222222-2222-2222-2222-222222222204"),
                Guid.Parse("22222222-2222-2222-2222-222222222205"),
                Guid.Parse("22222222-2222-2222-2222-222222222206"),
            ],
            [
                Guid.Parse("55555555-5555-5555-5555-555555557111"),
                Guid.Parse("55555555-5555-5555-5555-555555557112"),
                Guid.Parse("55555555-5555-5555-5555-555555557113"),
                Guid.Parse("55555555-5555-5555-5555-555555557114"),
                Guid.Parse("55555555-5555-5555-5555-555555557115"),
                Guid.Parse("55555555-5555-5555-5555-555555557116"),
            ]),
        new(
            MarketingServiceCatalogId,
            MarketingServiceCatalogRevisionId,
            MarketingServiceCatalogEventId,
            WellKnownDepartmentIds.Marketing,
            [
                Guid.Parse("22222222-2222-2222-2222-222222222301"),
                Guid.Parse("22222222-2222-2222-2222-222222222302"),
                Guid.Parse("22222222-2222-2222-2222-222222222303"),
                Guid.Parse("22222222-2222-2222-2222-222222222304"),
                Guid.Parse("22222222-2222-2222-2222-222222222305"),
                Guid.Parse("22222222-2222-2222-2222-222222222306"),
            ],
            [
                Guid.Parse("55555555-5555-5555-5555-555555557211"),
                Guid.Parse("55555555-5555-5555-5555-555555557212"),
                Guid.Parse("55555555-5555-5555-5555-555555557213"),
                Guid.Parse("55555555-5555-5555-5555-555555557214"),
                Guid.Parse("55555555-5555-5555-5555-555555557215"),
                Guid.Parse("55555555-5555-5555-5555-555555557216"),
            ]),
    ];

    public sealed record ServiceSeed(
        Guid Id,
        Guid RevisionId,
        Guid EventId,
        Guid OrganizationDepartmentId,
        string Slug,
        string Title,
        string Description,
        int DisplayOrder);

    public sealed record ServiceCatalogSeed(
        Guid Id,
        Guid RevisionId,
        Guid EventId,
        Guid OrganizationDepartmentId,
        Guid[] ServiceIds,
        Guid[] EntryIds);
}
