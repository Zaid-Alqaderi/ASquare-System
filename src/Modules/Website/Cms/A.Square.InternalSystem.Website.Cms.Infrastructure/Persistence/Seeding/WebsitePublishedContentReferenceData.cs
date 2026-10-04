using System.Security.Cryptography;
using System.Text;
using A.Square.InternalSystem.Website.Cms.Domain;
using A.Square.InternalSystem.Website.Content.Domain;

namespace A.Square.InternalSystem.Website.Cms.Infrastructure.Persistence.Seeding;

/// <summary>
/// Fixed GUIDs and a-square.org / WP14 baseline copy for Development published-content seeding.
/// Sourced from Main Website <c>RedesignedContentBaselineManifest</c> + contact/home seed data (git HEAD).
/// </summary>
internal static class WebsitePublishedContentReferenceData
{
    public static readonly DateTimeOffset SeedTimestamp =
        new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public static readonly Guid CorrelationId =
        Guid.Parse("66666666-6666-6666-6666-666666666601");

    public static readonly Guid CompanyProfileId =
        Guid.Parse("22222222-2222-2222-2222-222222222201");

    public static readonly Guid CompanyProfileRevisionId =
        Guid.Parse("55555555-5555-5555-5555-555555550001");

    public static readonly Guid CompanyProfileEventId =
        Guid.Parse("55555555-5555-5555-5555-555555550091");

    public static readonly Guid HomePageContentId =
        Guid.Parse("77777777-7777-7777-7777-777777770001");

    public static readonly Guid HomePageContentRevisionId =
        Guid.Parse("77777777-7777-7777-7777-777777770002");

    public static readonly Guid HomePagePublishedEventId =
        Guid.Parse("77777777-7777-7777-7777-777777770091");

    public static readonly Guid MissionBlockId =
        Guid.Parse("55555555-5555-5555-5555-555555550011");

    public static readonly Guid EcosystemBlockId =
        Guid.Parse("55555555-5555-5555-5555-555555550012");

    public static readonly Guid GivingBackBlockId =
        Guid.Parse("55555555-5555-5555-5555-555555550013");

    public static readonly Guid CallToActionBlockId =
        Guid.Parse("55555555-5555-5555-5555-555555550014");

    public static readonly Guid ContactPageContentId =
        Guid.Parse("88888888-8888-8888-8888-888888880001");

    public static readonly Guid ContactPageContentRevisionId =
        Guid.Parse("88888888-8888-8888-8888-888888880002");

    public static readonly Guid ContactPagePublishedEventId =
        Guid.Parse("88888888-8888-8888-8888-888888880091");

    public static readonly Guid ContactHeroSectionId =
        Guid.Parse("88888888-8888-8888-8888-888888880011");

    public static readonly Guid ContactServicePathSectionId =
        Guid.Parse("88888888-8888-8888-8888-888888880012");

    public static readonly Guid ContactCareerPathSectionId =
        Guid.Parse("88888888-8888-8888-8888-888888880013");

    public static readonly Guid ContactGeneralMeetingSectionId =
        Guid.Parse("88888888-8888-8888-8888-888888880014");

    public static readonly Guid EmailContactChannelId =
        Guid.Parse("33333333-3333-3333-3333-333333333301");

    public static readonly Guid EmailRevisionId =
        Guid.Parse("55555555-5555-5555-5555-555555555001");

    public static readonly Guid EmailEventId =
        Guid.Parse("55555555-5555-5555-5555-555555555091");

    public static readonly Guid InstagramContactChannelId =
        Guid.Parse("33333333-3333-3333-3333-333333333302");

    public static readonly Guid InstagramRevisionId =
        Guid.Parse("55555555-5555-5555-5555-555555555002");

    public static readonly Guid InstagramEventId =
        Guid.Parse("55555555-5555-5555-5555-555555555092");

    public static readonly Guid ItDepartmentId =
        Guid.Parse("11111111-1111-1111-1111-111111111101");

    public static readonly Guid EventsDepartmentId =
        Guid.Parse("11111111-1111-1111-1111-111111111102");

    public static readonly Guid MarketingDepartmentId =
        Guid.Parse("11111111-1111-1111-1111-111111111103");

    public static readonly Guid ItDepartmentRevisionId =
        Guid.Parse("55555555-5555-5555-5555-555555551001");

    public static readonly Guid ItDepartmentEventId =
        Guid.Parse("55555555-5555-5555-5555-555555551091");

    public static readonly Guid EventsDepartmentRevisionId =
        Guid.Parse("55555555-5555-5555-5555-555555552001");

    public static readonly Guid EventsDepartmentEventId =
        Guid.Parse("55555555-5555-5555-5555-555555552091");

    public static readonly Guid MarketingDepartmentRevisionId =
        Guid.Parse("55555555-5555-5555-5555-555555553001");

    public static readonly Guid MarketingDepartmentEventId =
        Guid.Parse("55555555-5555-5555-5555-555555553091");

    public const string CompanyName = "A Square";

    public const string CompanyTagline =
        "Bridging the Gap of Academic Learning & Real-World Impact";

    public const string CompanyDefinition =
        "A Square is a student-driven startup, bringing together students from technology, business, engineering, design, architecture, and media to build real-world client solutions.";

    public const string CompanyStory =
        "A Square was created to provide students and recent graduates with an environment where they can apply their knowledge, collaborate across different disciplines, and gain practical experience by working on real projects that create measurable value."
        + "\n\n"
        + "At its core, A Square brings together students from diverse fields—including technology, business, engineering, design, architecture, and media—to work as one team. Through collaboration, mentorship, and innovation, members develop practical solutions for businesses and startups while continuously learning from real challenges.";

    public const string CompanyVision =
        "To bridge the gap between academic education and the professional world by empowering students to gain real-world experience, develop practical skills, and build successful careers while creating meaningful solutions for businesses and communities.";

    public const string LegacyMission =
        "To create a collaborative ecosystem where students, graduates, and industry professionals work together to transform ideas into impactful projects. Through innovation, technology, mentorship, and hands-on experience, A Square equips the next generation with the knowledge, confidence, and opportunities needed to thrive in the real world.";

    public const string LeadershipParagraph =
        "We lead through clear strategy, open collaboration, and technology-driven quality—helping every team member turn ambitious ideas into dependable outcomes.";

    public const string OfficialEmail = "contact@a-square.org";
    public const string OfficialEmailMailto = "mailto:contact@a-square.org";
    public const string InstagramHandle = "asquare.jo";
    public const string InstagramUrl = "https://www.instagram.com/asquare.jo/";

    public static readonly string BaselinePayloadSha256 =
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{ContentBaselineIds.Wp14ApprovedV1}|{CompanyName}|{CompanyTagline}")))
            .ToLowerInvariant();

    public static readonly CompanyValueSeed[] Values =
    [
        new(Guid.Parse("55555555-5555-5555-5555-555555550021"), "Collaboration", "We believe the best ideas are built together through teamwork and shared knowledge.", 0),
        new(Guid.Parse("55555555-5555-5555-5555-555555550022"), "Innovation", "We embrace creativity and emerging technologies to solve real-world challenges.", 1),
        new(Guid.Parse("55555555-5555-5555-5555-555555550023"), "Growth", "We are committed to continuous learning, personal development, and professional excellence.", 2),
        new(Guid.Parse("55555555-5555-5555-5555-555555550024"), "Impact", "Every project we build is designed to create measurable value for clients, students, and society.", 3),
        new(Guid.Parse("55555555-5555-5555-5555-555555550025"), "Community", "We create opportunities and dedicate TEN percent of net profits to supporting financially struggling students.", 4),
        new(Guid.Parse("55555555-5555-5555-5555-555555550026"), "Integrity", "We work with honesty, responsibility, and accountability in every project and partnership.", 5),
    ];

    public static readonly HomeBlockSeed[] HomeBlocks =
    [
        new(MissionBlockId, HomeBlockKinds.Mission, "Real Careers, Built on Real Projects",
            "We turn academic learning into hands-on experience — helping students build practical skills and launch careers that create real value.", 0),
        new(EcosystemBlockId, HomeBlockKinds.Ecosystem, "Students, Graduates, and Industry — Together",
            "A collaborative space where mentorship, technology, and hands-on work turn ideas into impactful projects for the next generation.", 1),
        new(GivingBackBlockId, HomeBlockKinds.GivingBack, "10% of Profits Stay With Students",
            "A permanent commitment: ten percent of our net profits support students who can't afford to wait for opportunity.", 2),
        new(CallToActionBlockId, HomeBlockKinds.CallToAction, "Ready to Build With A Square?",
            "Collaborate with A Square student teams for software engineering, growth marketing, or event planning.", 3),
    ];

    public static readonly DepartmentSeed[] Departments =
    [
        new(
            ItDepartmentId,
            ItDepartmentRevisionId,
            ItDepartmentEventId,
            "it-solutions",
            DepartmentPublicRouteKeys.It,
            "Technology & IT Solutions",
            "Building Modern Software, Web Apps & Cloud Infrastructure",
            "The Technology & IT Solutions department at A Square harnesses top engineering and computer science talent from Jordan University of Science and Technology. We construct scalable cloud applications, custom software platforms, and modern web interfaces that solve complex business challenges.",
            "Building Modern Software, Web Apps & Cloud Infrastructure",
            "IT Powers the Infrastructure",
            "Our IT team builds high-converting web apps, registration systems, and digital dashboards that handle traffic smoothly.",
            0,
            [
                new(Guid.Parse("55555555-5555-5555-5555-555555551011"), "JUST Engineering & CS Talent", 0),
                new(Guid.Parse("55555555-5555-5555-5555-555555551012"), "Next.js & Cloud Native Stack", 1),
                new(Guid.Parse("55555555-5555-5555-5555-555555551013"), "Mentored Code Reviews & Security Audits", 2),
                new(Guid.Parse("55555555-5555-5555-5555-555555551014"), "Direct Student Impact & Skill Building", 3),
            ]),
        new(
            MarketingDepartmentId,
            MarketingDepartmentRevisionId,
            MarketingDepartmentEventId,
            "marketing",
            DepartmentPublicRouteKeys.Marketing,
            "Business, Marketing & Media",
            "Combining business strategy, data-driven digital marketing, architecture design, and media production for maximum market reach.",
            "The Business, Marketing & Media department brings together students from business, media, and design disciplines at Jordan University of Science and Technology. We craft compelling brand identities, execute multi-channel digital campaigns, and deliver strategic market research.",
            "Strategic Brand Growth, Market Research & Content Creation",
            "Marketing Drives Traffic",
            "Our marketing team builds brand awareness and funnels potential attendees or app users directly to your platform.",
            1,
            [
                new(Guid.Parse("55555555-5555-5555-5555-555555553011"), "Multidisciplinary Team Collaboration", 0),
                new(Guid.Parse("55555555-5555-5555-5555-555555553012"), "Data-Driven Marketing Funnels", 1),
                new(Guid.Parse("55555555-5555-5555-5555-555555553013"), "Creative Media & Architecture Assets", 2),
                new(Guid.Parse("55555555-5555-5555-5555-555555553014"), "Real Market Insights for Clients", 3),
            ]),
        new(
            EventsDepartmentId,
            EventsDepartmentRevisionId,
            EventsDepartmentEventId,
            "event-coordination",
            DepartmentPublicRouteKeys.EventPlanning,
            "Events & Experiential Production",
            "End-to-end event planning, university tech symposiums, corporate workshops, and live stage branding.",
            "The Events & Experiential Production team designs and manages memorable corporate gatherings, university hackathons, conferences, and launch events. We combine stage branding, audiovisual coordination, and guest management to deliver flawless experiences.",
            "Orchestrating High-Impact Conferences, Workshops & Launch Events",
            "Events Deliver Real-World Impact",
            "Our event team brings the brand to life with high-octane physical gatherings, audiovisual setups, and memorable guest experiences.",
            2,
            [
                new(Guid.Parse("55555555-5555-5555-5555-555555552011"), "Turnkey Stage & AV Production", 0),
                new(Guid.Parse("55555555-5555-5555-5555-555555552012"), "Seamless Guest & Student Registration", 1),
                new(Guid.Parse("55555555-5555-5555-5555-555555552013"), "Interactive Campus & Corporate Galas", 2),
                new(Guid.Parse("55555555-5555-5555-5555-555555552014"), "10% Net Profit Dedicated to Student Support", 3),
            ]),
    ];

    public sealed record CompanyValueSeed(Guid Id, string Title, string Description, int DisplayOrder);

    public sealed record HomeBlockSeed(Guid Id, string Kind, string Title, string Description, int DisplayOrder);

    public sealed record DepartmentFeatureSeed(Guid Id, string Title, int DisplayOrder);

    public sealed record DepartmentSeed(
        Guid Id,
        Guid RevisionId,
        Guid EventId,
        string Slug,
        string PublicRouteKey,
        string Name,
        string Summary,
        string Description,
        string Tagline,
        string ListingTitle,
        string ListingBody,
        int DisplayOrder,
        DepartmentFeatureSeed[] Features);
}
