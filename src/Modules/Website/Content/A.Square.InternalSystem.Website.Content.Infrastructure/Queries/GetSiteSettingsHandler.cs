using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Website.Content.Application.Contracts;
using A.Square.InternalSystem.Website.Content.Application.Site.GetSiteSettings;
using A.Square.InternalSystem.Website.Content.Domain;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Website.Content.Infrastructure.Queries;

internal sealed class GetSiteSettingsHandler(IInternalSystemDbSession dbContext) : IGetSiteSettings
{
    public async Task<PublicSiteSettingsDto?> ExecuteAsync(CancellationToken cancellationToken)
    {
        var settings = await dbContext.Set<WebsiteSettings>()
            .AsNoTracking()
            .SingleOrDefaultAsync(row => row.SiteKey == WebsiteSettings.MainSiteKey, cancellationToken);
        if (settings is null)
        {
            return null;
        }

        var schedule = AvailabilitySchedule.From(settings.TimeZoneId, settings.AvailabilityWindowsJson);
        return new PublicSiteSettingsDto(
            settings.MaintenanceMode,
            settings.MetadataDescription,
            settings.RobotsIndexingEnabled,
            settings.AnalyticsId,
            settings.LogoUrl,
            settings.FaviconUrl,
            WebsiteSettingsRules.ParseSocialLinks(settings.SocialLinksJson),
            new PublicAvailabilityDto(settings.TimeZoneId, schedule.Windows));
    }
}
