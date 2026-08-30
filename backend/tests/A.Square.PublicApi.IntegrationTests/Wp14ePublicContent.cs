using A.Square.PublicApi.Persistence.ContentBaseline;

namespace A.Square.PublicApi.IntegrationTests;

internal static class Wp14ePublicContent
{
    public static readonly string[] DepartmentSlugsInCatalogOrder =
    [
        "it-solutions",
        "marketing",
        "event-coordination",
    ];

    public static readonly string[] DepartmentRouteKeysInCatalogOrder =
    [
        "it",
        "marketing",
        "event-planning",
    ];

    public static readonly (string DepartmentSlug, string Title)[] ServicesInCatalogOrder =
    [
        ("it-solutions", "Web & Mobile Development"),
        ("it-solutions", "Software Engineering"),
        ("it-solutions", "UI/UX & Product Design"),
        ("it-solutions", "Technical Solutions"),
        ("it-solutions", "Digital Transformation"),
        ("it-solutions", "Security & Code Audits"),
        ("marketing", "Digital Growth & Campaigns"),
        ("marketing", "Social Media Management"),
        ("marketing", "Branding & Media Identity"),
        ("marketing", "Content Creation & Copywriting"),
        ("marketing", "Business & Market Research"),
        ("marketing", "PR & Brand Activations"),
        ("event-coordination", "Corporate & Campus Events"),
        ("event-coordination", "Conferences & Expos"),
        ("event-coordination", "Workshops & Masterclasses"),
        ("event-coordination", "Launch Events & Unveilings"),
        ("event-coordination", "Event Coordination & Logistics"),
        ("event-coordination", "Stage & Experiential Branding"),
    ];

    public static string DepartmentName(string slug) =>
        slug switch
        {
            "it-solutions" => RedesignedContentBaselineManifest.Departments[0].Name,
            "marketing" => RedesignedContentBaselineManifest.Departments[1].Name,
            "event-coordination" => RedesignedContentBaselineManifest.Departments[2].Name,
            _ => throw new ArgumentOutOfRangeException(nameof(slug), slug, "Unknown department slug."),
        };
}
