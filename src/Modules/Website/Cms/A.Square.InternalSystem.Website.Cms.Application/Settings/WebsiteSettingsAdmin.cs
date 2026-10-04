using A.Square.InternalSystem.Website.Content.Domain;

namespace A.Square.InternalSystem.Website.Cms.Application.Settings;

/// <summary>The full Main Website settings as the internal panel edits them.</summary>
public sealed record WebsiteSettingsDto(
    string? MetadataDescription,
    bool AllowSubmissions,
    bool AllowMeetings,
    bool AllowCareers,
    bool MaintenanceMode,
    IReadOnlyDictionary<string, string> SocialLinks,
    string? AnalyticsId,
    bool RobotsIndexingEnabled,
    string? LogoUrl,
    string? FaviconUrl,
    string TimeZoneId,
    IReadOnlyList<AvailabilityWindow> AvailabilityWindows,
    int BookingHorizonDays,
    Guid RowVersion,
    DateTimeOffset UpdatedAt);

/// <summary>Replaces every editable setting at once. <c>ExpectedRowVersion</c> guards against overwriting a newer save.</summary>
public sealed record UpdateWebsiteSettingsCommand(
    string? MetadataDescription,
    bool AllowSubmissions,
    bool AllowMeetings,
    bool AllowCareers,
    bool MaintenanceMode,
    IReadOnlyDictionary<string, string>? SocialLinks,
    string? AnalyticsId,
    bool RobotsIndexingEnabled,
    string? LogoUrl,
    string? FaviconUrl,
    string TimeZoneId,
    IReadOnlyList<AvailabilityWindow>? AvailabilityWindows,
    Guid ExpectedRowVersion,
    int? BookingHorizonDays = null);

public interface IWebsiteSettingsAdmin
{
    Task<CmsResult<WebsiteSettingsDto>> GetAsync(CancellationToken cancellationToken);

    Task<CmsResult<WebsiteSettingsDto>> UpdateAsync(
        UpdateWebsiteSettingsCommand command,
        CancellationToken cancellationToken);
}
