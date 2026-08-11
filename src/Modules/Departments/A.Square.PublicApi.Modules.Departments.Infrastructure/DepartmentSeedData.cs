namespace A.Square.PublicApi.Modules.Departments.Infrastructure;

/// <summary>
/// Deterministic department seed identifiers and values used by the initial migration.
/// </summary>
public static class DepartmentSeedData
{
    public static readonly DateTimeOffset SeedTimestamp =
        new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public static readonly Guid ItSolutionsId = Guid.Parse("11111111-1111-1111-1111-111111111101");
    public static readonly Guid EventCoordinationId = Guid.Parse("11111111-1111-1111-1111-111111111102");
    public static readonly Guid MarketingId = Guid.Parse("11111111-1111-1111-1111-111111111103");
    public static readonly Guid UnpublishedId = Guid.Parse("11111111-1111-1111-1111-111111111199");

    public const string ItSolutionsSlug = "it-solutions";
    public const string EventCoordinationSlug = "event-coordination";
    public const string MarketingSlug = "marketing";
    public const string UnpublishedSlug = "internal-draft-department";

    public const string ItSolutionsName = "IT Solutions";
    public const string EventCoordinationName = "Event Coordination";
    public const string MarketingName = "Marketing";
    public const string UnpublishedName = "Internal Draft Department";

    public const string ItSolutionsSummary =
        "Technology solutions that help organizations plan, build, and operate digital products.";

    public const string EventCoordinationSummary =
        "End-to-end coordination for campus and professional events with clear delivery ownership.";

    public const string MarketingSummary =
        "Brand, content, and campaign support that communicates A Square capabilities clearly.";

    public const string UnpublishedSummary =
        "Unpublished department used to verify public filtering.";

    public const string ItSolutionsDescription =
        "IT Solutions delivers software, infrastructure, and digital product capabilities for A Square clients.";

    public const string EventCoordinationDescription =
        "Event Coordination plans and executes events with reliable logistics, staffing, and client communication.";

    public const string MarketingDescription =
        "Marketing produces approved public messaging, campaigns, and content that support client discovery.";

    public const string UnpublishedDescription =
        "This department must never appear in public list responses.";
}
