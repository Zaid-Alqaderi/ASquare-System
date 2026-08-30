using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace A.Square.PublicApi.Persistence.ContentBaseline;

/// <summary>
/// Locked WP14D redesigned baseline constants, canonical payload serialization, and checksum.
/// Serialization is UTF-8, LF newlines, explicit null marker <c>__NULL__</c>, fixed field order.
/// Timestamps are omitted from the checksum; identity, keys, relationships, order, and copy are included.
/// </summary>
public static class RedesignedContentBaselineManifest
{
    public const string BaselineId = "wp14-approved-v1";
    public const string SystemActorCode = "wp14-baseline-migration";
    public const string CanonicalVersion = "WP14-APPROVED-V1-CANONICAL-PAYLOAD";
    public const string NullMarker = "__NULL__";
    public const int SchemaVersion = 1;

    public static readonly Guid CorrelationId =
        Guid.Parse("66666666-6666-6666-6666-666666666601");

    public static readonly Guid MarkerId =
        Guid.Parse("66666666-6666-6666-6666-666666666699");

    public static readonly DateTimeOffset SeedTimestamp =
        new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public static readonly Guid CompanyProfileId =
        Guid.Parse("22222222-2222-2222-2222-222222222201");

    public static readonly Guid ItDepartmentId =
        Guid.Parse("11111111-1111-1111-1111-111111111101");

    public static readonly Guid EventsDepartmentId =
        Guid.Parse("11111111-1111-1111-1111-111111111102");

    public static readonly Guid MarketingDepartmentId =
        Guid.Parse("11111111-1111-1111-1111-111111111103");

    public static readonly Guid EmailContactChannelId =
        Guid.Parse("33333333-3333-3333-3333-333333333301");

    public static readonly Guid InstagramContactChannelId =
        Guid.Parse("33333333-3333-3333-3333-333333333302");

    public static readonly Guid DepartmentCatalogId =
        Guid.Parse("44444444-4444-4444-4444-444444444401");

    public static readonly Guid ItServiceCatalogId =
        Guid.Parse("44444444-4444-4444-4444-444444444411");

    public static readonly Guid EventsServiceCatalogId =
        Guid.Parse("44444444-4444-4444-4444-444444444412");

    public static readonly Guid MarketingServiceCatalogId =
        Guid.Parse("44444444-4444-4444-4444-444444444413");

    public static readonly Guid ContactCatalogId =
        Guid.Parse("44444444-4444-4444-4444-444444444421");

    public static readonly Guid CompanyProfileRevisionId =
        Guid.Parse("55555555-5555-5555-5555-555555550001");

    public static readonly Guid MissionBlockId =
        Guid.Parse("55555555-5555-5555-5555-555555550011");

    public static readonly Guid EcosystemBlockId =
        Guid.Parse("55555555-5555-5555-5555-555555550012");

    public static readonly Guid GivingBackBlockId =
        Guid.Parse("55555555-5555-5555-5555-555555550013");

    public static readonly Guid CallToActionBlockId =
        Guid.Parse("55555555-5555-5555-5555-555555550014");

    public static readonly Guid CompanyProfileEventId =
        Guid.Parse("55555555-5555-5555-5555-555555550091");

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

    public static readonly Guid EmailRevisionId =
        Guid.Parse("55555555-5555-5555-5555-555555555001");

    public static readonly Guid EmailEventId =
        Guid.Parse("55555555-5555-5555-5555-555555555091");

    public static readonly Guid InstagramRevisionId =
        Guid.Parse("55555555-5555-5555-5555-555555555002");

    public static readonly Guid InstagramEventId =
        Guid.Parse("55555555-5555-5555-5555-555555555092");

    public static readonly Guid DepartmentCatalogRevisionId =
        Guid.Parse("55555555-5555-5555-5555-555555556001");

    public static readonly Guid DepartmentCatalogEventId =
        Guid.Parse("55555555-5555-5555-5555-555555556091");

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

    public static readonly Guid ContactCatalogRevisionId =
        Guid.Parse("55555555-5555-5555-5555-555555558001");

    public static readonly Guid ContactCatalogEventId =
        Guid.Parse("55555555-5555-5555-5555-555555558091");

    public const string CompanyName = "A Square";

    public const string CompanyTagline =
        "Bridging the Gap Between Academic Learning & Real-World Impact";

    public const string CompanyDefinition =
        "A Square is a student-driven startup founded at Jordan University of Science and Technology (JUST), bringing together students from technology, business, engineering, design, architecture, and media to build real-world client solutions.";

    public const string CompanyStory =
        "A Square was created to provide students and recent graduates with an environment where they can apply their knowledge, collaborate across different disciplines, and gain practical experience by working on real projects that create measurable value."
        + "\n\n"
        + "At its core, A Square brings together students from diverse fields—including technology, business, engineering, design, architecture, and media—to work as one team. Through collaboration, mentorship, and innovation, members develop practical solutions for businesses and startups while continuously learning from real challenges.";

    public const string CompanyVision =
        "To bridge the gap between academic education and the professional world by empowering students to gain real-world experience, develop practical skills, and build successful careers while creating meaningful solutions for businesses and communities.";

    public const string LegacyMission =
        "To create a collaborative ecosystem where students, graduates, and industry professionals work together to transform ideas into impactful projects. Through innovation, technology, mentorship, and hands-on experience, A Square equips the next generation with the knowledge, confidence, and opportunities needed to thrive in the real world.";

    public const string MissionTitle = "Real Careers, Built on Real Projects";

    public const string MissionDescription =
        "We turn academic learning into hands-on experience — helping students build practical skills and launch careers that create real value.";

    public const string EcosystemTitle = "Students, Graduates, and Industry — Together";

    public const string EcosystemDescription =
        "A collaborative space where mentorship, technology, and hands-on work turn ideas into impactful projects for the next generation.";

    public const string GivingBackTitle = "10% of Profits Stay With Students";

    public const string GivingBackDescription =
        "A permanent commitment: ten percent of our net profits support students at JUST who can't afford to wait for opportunity.";

    public const string CallToActionTitle = "Ready to Build With A Square?";

    public const string CallToActionBody =
        "Collaborate with A Square student teams for software engineering, growth marketing, or event planning.";

    public const string LeadershipParagraph =
        "We lead through clear strategy, open collaboration, and technology-driven quality—helping every team member turn ambitious ideas into dependable outcomes.";

    public const string OfficialEmail = "contact@a-square.org";
    public const string OfficialEmailMailto = "mailto:contact@a-square.org";
    public const string InstagramHandle = "asquare.jo";
    public const string InstagramUrl = "https://www.instagram.com/asquare.jo/";

    public const string LegacyValuesJson =
        "[{\"title\":\"Collaboration\",\"description\":\"We believe the best ideas are built together through teamwork and shared knowledge.\"},{\"title\":\"Innovation\",\"description\":\"We embrace creativity and emerging technologies to solve real-world challenges.\"},{\"title\":\"Growth\",\"description\":\"We are committed to continuous learning, personal development, and professional excellence.\"},{\"title\":\"Impact\",\"description\":\"Every project we build is designed to create measurable value for clients, students, and society.\"},{\"title\":\"Community\",\"description\":\"We invest in people by creating opportunities and dedicating ten percent of our net profits to supporting financially struggling students.\"},{\"title\":\"Integrity\",\"description\":\"We work with honesty, responsibility, and accountability in every project and partnership.\"}]";

    public static readonly HomeBlock[] HomeBlocks =
    [
        new(MissionBlockId, "Mission", MissionTitle, MissionDescription, 0),
        new(EcosystemBlockId, "Ecosystem", EcosystemTitle, EcosystemDescription, 1),
        new(GivingBackBlockId, "GivingBack", GivingBackTitle, GivingBackDescription, 2),
        new(CallToActionBlockId, "CallToAction", CallToActionTitle, CallToActionBody, 3),
    ];

    public static readonly ValueItem[] Values =
    [
        new(Guid.Parse("55555555-5555-5555-5555-555555550021"), "Collaboration", "We believe the best ideas are built together through teamwork and shared knowledge.", 0),
        new(Guid.Parse("55555555-5555-5555-5555-555555550022"), "Innovation", "We embrace creativity and emerging technologies to solve real-world challenges.", 1),
        new(Guid.Parse("55555555-5555-5555-5555-555555550023"), "Growth", "We are committed to continuous learning, personal development, and professional excellence.", 2),
        new(Guid.Parse("55555555-5555-5555-5555-555555550024"), "Impact", "Every project we build is designed to create measurable value for clients, students, and society.", 3),
        new(Guid.Parse("55555555-5555-5555-5555-555555550025"), "Community", "We create opportunities and dedicate TEN percent of net profits to supporting financially struggling students.", 4),
        new(Guid.Parse("55555555-5555-5555-5555-555555550026"), "Integrity", "We work with honesty, responsibility, and accountability in every project and partnership.", 5),
    ];

    public static readonly DepartmentBaseline[] Departments =
    [
        new(
            ItDepartmentId,
            ItDepartmentRevisionId,
            ItDepartmentEventId,
            "it-solutions",
            "it",
            "Technology & IT Solutions",
            "Student-driven technological innovation delivering custom software engineering, Next.js web applications, and digital transformation.",
            "The Technology & IT Solutions department at A Square harnesses top engineering and computer science talent from Jordan University of Science and Technology. We construct scalable cloud applications, custom software platforms, and modern web interfaces that solve complex business challenges.",
            "Building Modern Software, Web Apps & Cloud Infrastructure",
            "Student-driven technological innovation delivering custom software engineering, Next.js web applications, and digital transformation.",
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
            "marketing",
            "Business, Marketing & Media",
            "Combining business strategy, data-driven digital marketing, architecture design, and media production for maximum market reach.",
            "The Business, Marketing & Media department brings together students from business, media, and design disciplines at Jordan University of Science and Technology. We craft compelling brand identities, execute multi-channel digital campaigns, and deliver strategic market research.",
            "Strategic Brand Growth, Market Research & Content Creation",
            "Combining business strategy, data-driven digital marketing, architecture design, and media production for maximum market reach.",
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
            "event-planning",
            "Events & Experiential Production",
            "End-to-end event planning, university tech symposiums, corporate workshops, and live stage branding.",
            "The Events & Experiential Production team designs and manages memorable corporate gatherings, university hackathons, conferences, and launch events. We combine stage branding, audiovisual coordination, and guest management to deliver flawless experiences.",
            "Orchestrating High-Impact Conferences, Workshops & Launch Events",
            "End-to-end event planning, university tech symposiums, corporate workshops, and live stage branding.",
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

    public static readonly ServiceBaseline[] Services =
    [
        new(Guid.Parse("22222222-2222-2222-2222-222222222101"), Guid.Parse("55555555-5555-5555-5555-555555554001"), Guid.Parse("55555555-5555-5555-5555-555555554101"), ItDepartmentId, "web-and-mobile-development", "Web & Mobile Development", "High-performance web and mobile platforms engineered with Next.js, React, and TypeScript.", 0),
        new(Guid.Parse("22222222-2222-2222-2222-222222222102"), Guid.Parse("55555555-5555-5555-5555-555555554002"), Guid.Parse("55555555-5555-5555-5555-555555554102"), ItDepartmentId, "software-engineering", "Software Engineering", "Bespoke desktop, backend services, and scalable database architectures built for reliable performance.", 1),
        new(Guid.Parse("22222222-2222-2222-2222-222222222103"), Guid.Parse("55555555-5555-5555-5555-555555554003"), Guid.Parse("55555555-5555-5555-5555-555555554103"), ItDepartmentId, "ui-ux-and-product-design", "UI/UX & Product Design", "Intuitive interface designs, wireframes, and interactive prototypes built by talented student designers.", 2),
        new(Guid.Parse("22222222-2222-2222-2222-222222222104"), Guid.Parse("55555555-5555-5555-5555-555555554004"), Guid.Parse("55555555-5555-5555-5555-555555554104"), ItDepartmentId, "technical-solutions", "Technical Solutions", "API integrations, workflow automations, and cloud system optimizations tailored for startups and businesses.", 3),
        new(Guid.Parse("22222222-2222-2222-2222-222222222105"), Guid.Parse("55555555-5555-5555-5555-555555554005"), Guid.Parse("55555555-5555-5555-5555-555555554105"), ItDepartmentId, "digital-transformation", "Digital Transformation", "Guiding traditional organizations into modern automated workflows and agile technological frameworks.", 4),
        new(Guid.Parse("22222222-2222-2222-2222-222222222106"), Guid.Parse("55555555-5555-5555-5555-555555554006"), Guid.Parse("55555555-5555-5555-5555-555555554106"), ItDepartmentId, "security-and-code-audits", "Security & Code Audits", "Rigorous code reviews, security testing, and performance optimization for web and software systems.", 5),
        new(Guid.Parse("22222222-2222-2222-2222-222222222201"), Guid.Parse("55555555-5555-5555-5555-555555554007"), Guid.Parse("55555555-5555-5555-5555-555555554107"), EventsDepartmentId, "corporate-and-campus-events", "Corporate & Campus Events", "University summits, corporate galas, hackathons, and interdisciplinary student competitions.", 0),
        new(Guid.Parse("22222222-2222-2222-2222-222222222202"), Guid.Parse("55555555-5555-5555-5555-555555554008"), Guid.Parse("55555555-5555-5555-5555-555555554108"), EventsDepartmentId, "conferences-and-expos", "Conferences & Expos", "Large-scale industry conventions featuring multi-stage production, guest speakers, and sponsor booths.", 1),
        new(Guid.Parse("22222222-2222-2222-2222-222222222203"), Guid.Parse("55555555-5555-5555-5555-555555554009"), Guid.Parse("55555555-5555-5555-5555-555555554109"), EventsDepartmentId, "workshops-and-masterclasses", "Workshops & Masterclasses", "Hands-on professional development sessions and technical training workshops.", 2),
        new(Guid.Parse("22222222-2222-2222-2222-222222222204"), Guid.Parse("55555555-5555-5555-5555-555555554010"), Guid.Parse("55555555-5555-5555-5555-555555554110"), EventsDepartmentId, "launch-events-and-unveilings", "Launch Events & Unveilings", "High-octane reveal events for new startup products, applications, and university initiatives.", 3),
        new(Guid.Parse("22222222-2222-2222-2222-222222222205"), Guid.Parse("55555555-5555-5555-5555-555555554011"), Guid.Parse("55555555-5555-5555-5555-555555554111"), EventsDepartmentId, "event-coordination-and-logistics", "Event Coordination & Logistics", "Venue management, audiovisual engineering, registration systems, and VIP reception services.", 4),
        new(Guid.Parse("22222222-2222-2222-2222-222222222206"), Guid.Parse("55555555-5555-5555-5555-555555554012"), Guid.Parse("55555555-5555-5555-5555-555555554112"), EventsDepartmentId, "stage-and-experiential-branding", "Stage & Experiential Branding", "Custom stage graphics, lighting setups, interactive photo displays, and attendee media kits.", 5),
        new(Guid.Parse("22222222-2222-2222-2222-222222222301"), Guid.Parse("55555555-5555-5555-5555-555555554013"), Guid.Parse("55555555-5555-5555-5555-555555554113"), MarketingDepartmentId, "digital-growth-and-campaigns", "Digital Growth & Campaigns", "Performance marketing, targeted social ad campaigns, and conversion funnel optimization.", 0),
        new(Guid.Parse("22222222-2222-2222-2222-222222222302"), Guid.Parse("55555555-5555-5555-5555-555555554014"), Guid.Parse("55555555-5555-5555-5555-555555554114"), MarketingDepartmentId, "social-media-management", "Social Media Management", "Strategic content planning, community engagement, and brand storytelling across major social platforms.", 1),
        new(Guid.Parse("22222222-2222-2222-2222-222222222303"), Guid.Parse("55555555-5555-5555-5555-555555554015"), Guid.Parse("55555555-5555-5555-5555-555555554115"), MarketingDepartmentId, "branding-and-media-identity", "Branding & Media Identity", "Distinctive logo design, brand guidelines, architectural visual identity, and media asset production.", 2),
        new(Guid.Parse("22222222-2222-2222-2222-222222222304"), Guid.Parse("55555555-5555-5555-5555-555555554016"), Guid.Parse("55555555-5555-5555-5555-555555554116"), MarketingDepartmentId, "content-creation-and-copywriting", "Content Creation & Copywriting", "High-quality editorial copy, video production, graphic design, and media storytelling.", 3),
        new(Guid.Parse("22222222-2222-2222-2222-222222222305"), Guid.Parse("55555555-5555-5555-5555-555555554017"), Guid.Parse("55555555-5555-5555-5555-555555554117"), MarketingDepartmentId, "business-and-market-research", "Business & Market Research", "Comprehensive competitor analysis, consumer behavior trends, and actionable growth roadmaps.", 4),
        new(Guid.Parse("22222222-2222-2222-2222-222222222306"), Guid.Parse("55555555-5555-5555-5555-555555554018"), Guid.Parse("55555555-5555-5555-5555-555555554118"), MarketingDepartmentId, "pr-and-brand-activations", "PR & Brand Activations", "Strategic outreach, press releases, and interactive brand launch campaigns.", 5),
    ];

    public static readonly CatalogEntry[] DepartmentCatalogEntries =
    [
        new(Guid.Parse("55555555-5555-5555-5555-555555556011"), ItDepartmentId, 0),
        new(Guid.Parse("55555555-5555-5555-5555-555555556012"), MarketingDepartmentId, 1),
        new(Guid.Parse("55555555-5555-5555-5555-555555556013"), EventsDepartmentId, 2),
    ];

    public static readonly ServiceCatalogEntry[] ServiceCatalogEntries =
    [
        new(Guid.Parse("55555555-5555-5555-5555-555555557011"), ItServiceCatalogRevisionId, ItDepartmentId, Guid.Parse("22222222-2222-2222-2222-222222222101"), 0),
        new(Guid.Parse("55555555-5555-5555-5555-555555557012"), ItServiceCatalogRevisionId, ItDepartmentId, Guid.Parse("22222222-2222-2222-2222-222222222102"), 1),
        new(Guid.Parse("55555555-5555-5555-5555-555555557013"), ItServiceCatalogRevisionId, ItDepartmentId, Guid.Parse("22222222-2222-2222-2222-222222222103"), 2),
        new(Guid.Parse("55555555-5555-5555-5555-555555557014"), ItServiceCatalogRevisionId, ItDepartmentId, Guid.Parse("22222222-2222-2222-2222-222222222104"), 3),
        new(Guid.Parse("55555555-5555-5555-5555-555555557015"), ItServiceCatalogRevisionId, ItDepartmentId, Guid.Parse("22222222-2222-2222-2222-222222222105"), 4),
        new(Guid.Parse("55555555-5555-5555-5555-555555557016"), ItServiceCatalogRevisionId, ItDepartmentId, Guid.Parse("22222222-2222-2222-2222-222222222106"), 5),
        new(Guid.Parse("55555555-5555-5555-5555-555555557111"), EventsServiceCatalogRevisionId, EventsDepartmentId, Guid.Parse("22222222-2222-2222-2222-222222222201"), 0),
        new(Guid.Parse("55555555-5555-5555-5555-555555557112"), EventsServiceCatalogRevisionId, EventsDepartmentId, Guid.Parse("22222222-2222-2222-2222-222222222202"), 1),
        new(Guid.Parse("55555555-5555-5555-5555-555555557113"), EventsServiceCatalogRevisionId, EventsDepartmentId, Guid.Parse("22222222-2222-2222-2222-222222222203"), 2),
        new(Guid.Parse("55555555-5555-5555-5555-555555557114"), EventsServiceCatalogRevisionId, EventsDepartmentId, Guid.Parse("22222222-2222-2222-2222-222222222204"), 3),
        new(Guid.Parse("55555555-5555-5555-5555-555555557115"), EventsServiceCatalogRevisionId, EventsDepartmentId, Guid.Parse("22222222-2222-2222-2222-222222222205"), 4),
        new(Guid.Parse("55555555-5555-5555-5555-555555557116"), EventsServiceCatalogRevisionId, EventsDepartmentId, Guid.Parse("22222222-2222-2222-2222-222222222206"), 5),
        new(Guid.Parse("55555555-5555-5555-5555-555555557211"), MarketingServiceCatalogRevisionId, MarketingDepartmentId, Guid.Parse("22222222-2222-2222-2222-222222222301"), 0),
        new(Guid.Parse("55555555-5555-5555-5555-555555557212"), MarketingServiceCatalogRevisionId, MarketingDepartmentId, Guid.Parse("22222222-2222-2222-2222-222222222302"), 1),
        new(Guid.Parse("55555555-5555-5555-5555-555555557213"), MarketingServiceCatalogRevisionId, MarketingDepartmentId, Guid.Parse("22222222-2222-2222-2222-222222222303"), 2),
        new(Guid.Parse("55555555-5555-5555-5555-555555557214"), MarketingServiceCatalogRevisionId, MarketingDepartmentId, Guid.Parse("22222222-2222-2222-2222-222222222304"), 3),
        new(Guid.Parse("55555555-5555-5555-5555-555555557215"), MarketingServiceCatalogRevisionId, MarketingDepartmentId, Guid.Parse("22222222-2222-2222-2222-222222222305"), 4),
        new(Guid.Parse("55555555-5555-5555-5555-555555557216"), MarketingServiceCatalogRevisionId, MarketingDepartmentId, Guid.Parse("22222222-2222-2222-2222-222222222306"), 5),
    ];

    public static readonly CatalogEntry[] ContactCatalogEntries =
    [
        new(Guid.Parse("55555555-5555-5555-5555-555555558011"), EmailContactChannelId, 0),
        new(Guid.Parse("55555555-5555-5555-5555-555555558012"), InstagramContactChannelId, 1),
    ];

    public static string CompanyProfileRevisionChecksum =>
        Sha256Hex(CompanyName, CompanyTagline, CompanyDefinition, CompanyStory, CompanyVision, NullMarker, NullMarker);

    public static string ComputeContentChecksumHex()
    {
        return Sha256Hex(Encoding.UTF8.GetBytes(SerializeCanonicalPayload()));
    }

    public static string SerializeCanonicalPayload()
    {
        var builder = new StringBuilder();
        builder.Append(CanonicalVersion).Append('\n');
        builder.Append("encoding=utf8\n");
        builder.Append("newline=lf\n");
        builder.Append("null=").Append(NullMarker).Append('\n');
        builder.Append("baseline_id=").Append(BaselineId).Append('\n');
        builder.Append("correlation_id=").Append(Format(CorrelationId)).Append('\n');
        builder.Append("company_profile=").Append(Format(CompanyProfileId)).Append('|').Append(CompanyName).Append('|')
            .Append(CompanyTagline).Append('|').Append(CompanyDefinition).Append('|').Append(CompanyStory).Append('|')
            .Append(CompanyVision).Append('|').Append(Format(CompanyProfileRevisionId)).Append('|')
            .Append(Format(CompanyProfileEventId)).Append('\n');
        foreach (var block in HomeBlocks)
        {
            builder.Append("home_block=").Append(Format(block.Id)).Append('|').Append(block.Kind).Append('|')
                .Append(block.Title).Append('|').Append(block.Description).Append('|')
                .Append(block.DisplayOrder.ToString(CultureInfo.InvariantCulture)).Append('\n');
        }

        foreach (var value in Values)
        {
            builder.Append("value=").Append(Format(value.Id)).Append('|').Append(value.Title).Append('|')
                .Append(value.Description).Append('|')
                .Append(value.DisplayOrder.ToString(CultureInfo.InvariantCulture)).Append('\n');
        }

        builder.Append("contact_channel=").Append(Format(EmailContactChannelId)).Append("|email|")
            .Append(OfficialEmail).Append('|').Append(OfficialEmailMailto).Append('|')
            .Append(Format(EmailRevisionId)).Append('|').Append(Format(EmailEventId)).Append('\n');
        builder.Append("contact_channel=").Append(Format(InstagramContactChannelId)).Append("|instagram|")
            .Append(InstagramHandle).Append('|').Append(InstagramUrl).Append('|')
            .Append(Format(InstagramRevisionId)).Append('|').Append(Format(InstagramEventId)).Append('\n');
        builder.Append("department_catalog=").Append(Format(DepartmentCatalogId)).Append("|1|")
            .Append(Format(DepartmentCatalogRevisionId)).Append('|').Append(Format(DepartmentCatalogEventId)).Append('\n');
        builder.Append("service_catalog=").Append(Format(ItServiceCatalogId)).Append('|').Append(Format(ItDepartmentId))
            .Append('|').Append(Format(ItServiceCatalogRevisionId)).Append('|').Append(Format(ItServiceCatalogEventId)).Append('\n');
        builder.Append("service_catalog=").Append(Format(EventsServiceCatalogId)).Append('|').Append(Format(EventsDepartmentId))
            .Append('|').Append(Format(EventsServiceCatalogRevisionId)).Append('|').Append(Format(EventsServiceCatalogEventId)).Append('\n');
        builder.Append("service_catalog=").Append(Format(MarketingServiceCatalogId)).Append('|').Append(Format(MarketingDepartmentId))
            .Append('|').Append(Format(MarketingServiceCatalogRevisionId)).Append('|').Append(Format(MarketingServiceCatalogEventId)).Append('\n');
        builder.Append("contact_catalog=").Append(Format(ContactCatalogId)).Append('|').Append(Format(CompanyProfileId))
            .Append('|').Append(Format(ContactCatalogRevisionId)).Append('|').Append(Format(ContactCatalogEventId)).Append('\n');

        foreach (var department in Departments)
        {
            builder.Append("department=").Append(Format(department.Id)).Append('|').Append(department.Slug).Append('|')
                .Append(department.PublicRouteKey).Append('|').Append(department.Name).Append('|')
                .Append(department.Summary).Append('|').Append(department.Description).Append('|')
                .Append(department.Tagline).Append('|').Append(department.ShortDescription).Append('|')
                .Append(department.ListingTitle).Append('|').Append(department.ListingBody).Append('|')
                .Append(LeadershipParagraph).Append('|')
                .Append(department.PublicOrder.ToString(CultureInfo.InvariantCulture)).Append('|')
                .Append(Format(department.RevisionId)).Append('|').Append(Format(department.EventId)).Append('\n');
            foreach (var feature in department.Features)
            {
                builder.Append("feature=").Append(Format(feature.Id)).Append('|').Append(Format(department.Id)).Append('|')
                    .Append(feature.Title).Append('|').Append(NullMarker).Append('|')
                    .Append(feature.DisplayOrder.ToString(CultureInfo.InvariantCulture)).Append('\n');
            }
        }

        foreach (var service in Services)
        {
            builder.Append("service=").Append(Format(service.Id)).Append('|').Append(Format(service.DepartmentId)).Append('|')
                .Append(service.Slug).Append('|').Append(service.Title).Append('|').Append(service.Description).Append('|')
                .Append(service.CatalogOrder.ToString(CultureInfo.InvariantCulture)).Append('|')
                .Append(Format(service.RevisionId)).Append('|').Append(Format(service.EventId)).Append('\n');
        }

        foreach (var entry in DepartmentCatalogEntries)
        {
            builder.Append("department_catalog_entry=").Append(Format(entry.Id)).Append('|')
                .Append(Format(entry.TargetId)).Append('|')
                .Append(entry.DisplayOrder.ToString(CultureInfo.InvariantCulture)).Append('\n');
        }

        foreach (var entry in ServiceCatalogEntries)
        {
            builder.Append("service_catalog_entry=").Append(Format(entry.Id)).Append('|')
                .Append(Format(entry.RevisionId)).Append('|').Append(Format(entry.DepartmentId)).Append('|')
                .Append(Format(entry.ServiceId)).Append('|')
                .Append(entry.DisplayOrder.ToString(CultureInfo.InvariantCulture)).Append('\n');
        }

        foreach (var entry in ContactCatalogEntries)
        {
            builder.Append("contact_catalog_entry=").Append(Format(entry.Id)).Append('|')
                .Append(Format(entry.TargetId)).Append('|')
                .Append(entry.DisplayOrder.ToString(CultureInfo.InvariantCulture)).Append('\n');
        }

        return builder.ToString();
    }

    public static string Sha256Hex(params string?[] parts)
    {
        var payload = string.Join('\n', parts.Select(part => part ?? NullMarker));
        return Sha256Hex(Encoding.UTF8.GetBytes(payload));
    }

    public static string Sha256Hex(byte[] bytes)
    {
        var hash = SHA256.HashData(bytes);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    public static string Format(Guid value) => value.ToString("D");

    public sealed record HomeBlock(Guid Id, string Kind, string Title, string Description, int DisplayOrder);

    public sealed record ValueItem(Guid Id, string Title, string Description, int DisplayOrder);

    public sealed record FeatureItem(Guid Id, string Title, int DisplayOrder);

    public sealed record DepartmentBaseline(
        Guid Id,
        Guid RevisionId,
        Guid EventId,
        string Slug,
        string PublicRouteKey,
        string Name,
        string Summary,
        string Description,
        string Tagline,
        string ShortDescription,
        string ListingTitle,
        string ListingBody,
        int PublicOrder,
        FeatureItem[] Features);

    public sealed record ServiceBaseline(
        Guid Id,
        Guid RevisionId,
        Guid EventId,
        Guid DepartmentId,
        string Slug,
        string Title,
        string Description,
        int CatalogOrder);

    public sealed record CatalogEntry(Guid Id, Guid TargetId, int DisplayOrder);

    public sealed record ServiceCatalogEntry(
        Guid Id,
        Guid RevisionId,
        Guid DepartmentId,
        Guid ServiceId,
        int DisplayOrder);
}
