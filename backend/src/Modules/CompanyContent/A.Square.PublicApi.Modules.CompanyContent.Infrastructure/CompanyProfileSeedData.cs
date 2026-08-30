using A.Square.PublicApi.Modules.CompanyContent.Domain;
using System.Text.Json;

namespace A.Square.PublicApi.Modules.CompanyContent.Infrastructure;

/// <summary>
/// Deterministic approved company-profile content used by the production seed.
/// </summary>
public static class CompanyProfileSeedData
{
    private static readonly JsonSerializerOptions SerializerOptions =
        new(JsonSerializerDefaults.Web);

    public static readonly Guid PublishedProfileId =
        Guid.Parse("22222222-2222-2222-2222-222222222201");

    public static readonly DateTimeOffset SeedTimestamp =
        new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public const string Name = "A Square";

    public const string Tagline =
        "Bridging the Gap Between Academic Learning & Real-World Impact";

    public const string Definition =
        "A Square is a student-driven startup founded at Jordan University of Science and Technology (JUST), bringing together students from technology, business, engineering, design, architecture, and media to build real-world client solutions.";

    public const string Story =
        "A Square was created to provide students and recent graduates with an environment where they can apply their knowledge, collaborate across different disciplines, and gain practical experience by working on real projects that create measurable value."
        + "\n\n"
        + "At its core, A Square brings together students from diverse fields—including technology, business, engineering, design, architecture, and media—to work as one team. Through collaboration, mentorship, and innovation, members develop practical solutions for businesses and startups while continuously learning from real challenges.";

    public const string Mission =
        "To create a collaborative ecosystem where students, graduates, and industry professionals work together to transform ideas into impactful projects. Through innovation, technology, mentorship, and hands-on experience, A Square equips the next generation with the knowledge, confidence, and opportunities needed to thrive in the real world.";

    public const string Vision =
        "To bridge the gap between academic education and the professional world by empowering students to gain real-world experience, develop practical skills, and build successful careers while creating meaningful solutions for businesses and communities.";

    public const string CollaborationTitle = "Collaboration";
    public const string CollaborationDescription =
        "We believe the best ideas are built together through teamwork and shared knowledge.";

    public const string InnovationTitle = "Innovation";
    public const string InnovationDescription =
        "We embrace creativity and emerging technologies to solve real-world challenges.";

    public const string GrowthTitle = "Growth";
    public const string GrowthDescription =
        "We are committed to continuous learning, personal development, and professional excellence.";

    public const string ImpactTitle = "Impact";
    public const string ImpactDescription =
        "Every project we build is designed to create measurable value for clients, students, and society.";

    public const string CommunityTitle = "Community";
    public const string CommunityDescription =
        "We invest in people by creating opportunities and dedicating ten percent of our net profits to supporting financially struggling students.";

    public const string IntegrityTitle = "Integrity";
    public const string IntegrityDescription =
        "We work with honesty, responsibility, and accountability in every project and partnership.";

    public static IReadOnlyList<CompanyValue> Values { get; } =
        Array.AsReadOnly(
            new[]
            {
                new CompanyValue(CollaborationTitle, CollaborationDescription),
                new CompanyValue(InnovationTitle, InnovationDescription),
                new CompanyValue(GrowthTitle, GrowthDescription),
                new CompanyValue(ImpactTitle, ImpactDescription),
                new CompanyValue(CommunityTitle, CommunityDescription),
                new CompanyValue(IntegrityTitle, IntegrityDescription),
            });

    public static string ValuesJson { get; } =
        JsonSerializer.Serialize(Values, SerializerOptions);
}
