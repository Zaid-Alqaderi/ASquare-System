using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Website.Content.Domain;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Website.Cms.Infrastructure.Persistence.Seeding;

/// <summary>
/// Development-only: the migration seeds the settings row with every intake channel closed (fail closed), which would make
/// a fresh local database refuse every form. This opens the three channels once, and never touches a row that a developer
/// has since edited in the panel.
/// </summary>
public sealed class WebsiteSettingsDevelopmentSeeder(IInternalSystemDbSession dbContext, TimeProvider timeProvider)
{
    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        var settings = await dbContext.Set<WebsiteSettings>()
            .SingleOrDefaultAsync(row => row.SiteKey == WebsiteSettings.MainSiteKey, cancellationToken);
        if (settings is null || settings.UpdatedAt != settings.CreatedAt)
        {
            return;
        }

        settings.AllowSubmissions = true;
        settings.AllowMeetings = true;
        settings.AllowCareers = true;
        settings.UpdatedAt = timeProvider.GetUtcNow();
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
