using A.Square.InternalSystem.Website.Content.Application.Contracts;

namespace A.Square.InternalSystem.Website.Content.Application.Site.GetSiteSettings;

public interface IGetSiteSettings
{
    /// <summary>Null when the settings row does not exist.</summary>
    Task<PublicSiteSettingsDto?> ExecuteAsync(CancellationToken cancellationToken);
}
