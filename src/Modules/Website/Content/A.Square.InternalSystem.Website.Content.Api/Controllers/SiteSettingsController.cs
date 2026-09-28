using A.Square.InternalSystem.Website.Content.Application.Site.GetSiteSettings;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace A.Square.InternalSystem.Website.Content.Api.Controllers;

/// <summary>Public, read-only Main Website settings (maintenance, SEO, branding, schedule). Writes are in the Cms module.</summary>
[ApiController]
[AllowAnonymous]
[Route("api/v1/site-settings")]
public sealed class SiteSettingsController(IGetSiteSettings getSiteSettings) : ControllerBase
{
    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> GetAsync(CancellationToken cancellationToken)
    {
        var settings = await getSiteSettings.ExecuteAsync(cancellationToken);
        return settings is null ? NotFound() : Ok(settings);
    }
}
