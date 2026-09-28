using A.Square.InternalSystem.Website.Content.Domain;

namespace A.Square.InternalSystem.Website.Content.Application.Contracts;

/// <summary>The weekly schedule the public site shows for meetings, in the business time zone.</summary>
public sealed record PublicAvailabilityDto(string TimeZoneId, IReadOnlyList<AvailabilityWindow> Windows);

/// <summary>
/// The parts of the Main Website settings the public site needs to render itself: maintenance state, SEO and branding
/// values and the availability schedule. Intake gates are published separately by <c>submission-settings</c>.
/// </summary>
public sealed record PublicSiteSettingsDto(
    bool MaintenanceMode,
    string? MetadataDescription,
    bool RobotsIndexingEnabled,
    string? AnalyticsId,
    string? LogoUrl,
    string? FaviconUrl,
    IReadOnlyDictionary<string, string> SocialLinks,
    PublicAvailabilityDto Availability);
