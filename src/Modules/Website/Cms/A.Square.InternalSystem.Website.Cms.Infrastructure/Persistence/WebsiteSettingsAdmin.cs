using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Website.Cms.Application;
using A.Square.InternalSystem.Website.Cms.Application.Settings;
using A.Square.InternalSystem.Website.Cms.Domain;
using A.Square.InternalSystem.Website.Content.Domain;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Website.Cms.Infrastructure.Persistence;

/// <summary>
/// The single writer of <c>website_settings</c> (D-034: Website.Cms writes the Website tables at launch). Every change
/// is validated here, applies immediately (intake handlers read the row per request) and is guarded by the row version.
/// </summary>
internal sealed class WebsiteSettingsAdmin(
    IInternalSystemDbSession dbContext,
    TimeProvider timeProvider) : IWebsiteSettingsAdmin
{
    public async Task<CmsResult<WebsiteSettingsDto>> GetAsync(CancellationToken cancellationToken)
    {
        var settings = await LoadAsync(asNoTracking: true, cancellationToken);
        return settings is null
            ? CmsResult<WebsiteSettingsDto>.Failure(CmsErrorCodes.NotFound, "Website settings are not configured.")
            : CmsResult<WebsiteSettingsDto>.Success(ToDto(settings));
    }

    public async Task<CmsResult<WebsiteSettingsDto>> UpdateAsync(
        UpdateWebsiteSettingsCommand command,
        CancellationToken cancellationToken)
    {
        var settings = await LoadAsync(asNoTracking: false, cancellationToken);
        if (settings is null)
        {
            return CmsResult<WebsiteSettingsDto>.Failure(CmsErrorCodes.NotFound, "Website settings are not configured.");
        }

        if (settings.RowVersion != command.ExpectedRowVersion)
        {
            return Stale(settings);
        }

        if (!WebsiteSettingsRules.TryNormalizeDescription(command.MetadataDescription, out var description, out var error)
            || !WebsiteSettingsRules.TryNormalizeUrl(command.LogoUrl, allowRootRelative: true, out var logo, out error)
            || !WebsiteSettingsRules.TryNormalizeUrl(command.FaviconUrl, allowRootRelative: true, out var favicon, out error)
            || !WebsiteSettingsRules.TryNormalizeAnalyticsId(command.AnalyticsId, out var analytics, out error)
            || !WebsiteSettingsRules.TryNormalizeSocialLinks(command.SocialLinks, out var social, out error))
        {
            return Invalid(error);
        }

        if (!AvailabilitySchedule.IsValidTimeZone(command.TimeZoneId))
        {
            return Invalid("timeZoneId must be a recognized IANA time zone (for example Asia/Amman).");
        }

        if (!AvailabilitySchedule.TryNormalize(command.AvailabilityWindows, out var windows, out error))
        {
            return Invalid(error);
        }

        var horizon = command.BookingHorizonDays ?? settings.BookingHorizonDays;
        if (!AvailabilitySchedule.IsValidBookingHorizon(horizon))
        {
            return Invalid(
                $"bookingHorizonDays must be between {AvailabilitySchedule.MinBookingHorizonDays} and {AvailabilitySchedule.MaxBookingHorizonDays}.");
        }

        settings.MetadataDescription = description;
        settings.AllowSubmissions = command.AllowSubmissions;
        settings.AllowMeetings = command.AllowMeetings;
        settings.AllowCareers = command.AllowCareers;
        settings.MaintenanceMode = command.MaintenanceMode;
        settings.SocialLinksJson = WebsiteSettingsRules.SerializeSocialLinks(social);
        settings.AnalyticsId = analytics;
        settings.RobotsIndexingEnabled = command.RobotsIndexingEnabled;
        settings.LogoUrl = logo;
        settings.FaviconUrl = favicon;
        settings.TimeZoneId = command.TimeZoneId.Trim();
        settings.AvailabilityWindowsJson = AvailabilitySchedule.Serialize(windows);
        settings.BookingHorizonDays = horizon;
        settings.UpdatedAt = timeProvider.GetUtcNow();

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return CmsResult<WebsiteSettingsDto>.Failure(
                CmsErrorCodes.Conflict,
                "The settings were changed by someone else. Reload and try again.");
        }

        return CmsResult<WebsiteSettingsDto>.Success(ToDto(settings));
    }

    private Task<WebsiteSettings?> LoadAsync(bool asNoTracking, CancellationToken cancellationToken)
    {
        var query = dbContext.Set<WebsiteSettings>().AsQueryable();
        if (asNoTracking)
        {
            query = query.AsNoTracking();
        }

        return query.SingleOrDefaultAsync(row => row.SiteKey == WebsiteSettings.MainSiteKey, cancellationToken);
    }

    private static CmsResult<WebsiteSettingsDto> Stale(WebsiteSettings current) =>
        CmsResult<WebsiteSettingsDto>.Failure(
            CmsErrorCodes.Conflict,
            "The settings were changed by someone else. Reload and try again.",
            ToDto(current));

    private static CmsResult<WebsiteSettingsDto> Invalid(string? detail) =>
        CmsResult<WebsiteSettingsDto>.Failure(CmsErrorCodes.Validation, detail ?? "The settings are not valid.");

    private static WebsiteSettingsDto ToDto(WebsiteSettings settings) =>
        new(
            settings.MetadataDescription,
            settings.AllowSubmissions,
            settings.AllowMeetings,
            settings.AllowCareers,
            settings.MaintenanceMode,
            WebsiteSettingsRules.ParseSocialLinks(settings.SocialLinksJson),
            settings.AnalyticsId,
            settings.RobotsIndexingEnabled,
            settings.LogoUrl,
            settings.FaviconUrl,
            settings.TimeZoneId,
            AvailabilitySchedule.From(settings.TimeZoneId, settings.AvailabilityWindowsJson).Windows,
            settings.BookingHorizonDays,
            settings.RowVersion,
            settings.UpdatedAt);
}
