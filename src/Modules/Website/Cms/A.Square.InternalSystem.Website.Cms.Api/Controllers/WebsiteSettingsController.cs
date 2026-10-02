using A.Square.InternalSystem.Website.Cms.Application.Settings;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace A.Square.InternalSystem.Website.Cms.Api.Controllers;

/// <summary>
/// The Main Website control panel's settings (intake gates, maintenance, SEO and branding, availability schedule).
/// Restricted to the active CEO or company-wide Administration.
/// </summary>
[Authorize]
[ServiceFilter(typeof(WebsiteSettingsAuthorizationFilter))]
[ApiController]
[Route("api/internal/v1/website/settings")]
public sealed class WebsiteSettingsController(IWebsiteSettingsAdmin settings) : ControllerBase
{
    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> GetAsync(CancellationToken cancellationToken) =>
        CmsActionResults.From(await settings.GetAsync(cancellationToken));

    [HttpPut]
    public async Task<IActionResult> PutAsync(
        [FromBody] UpdateWebsiteSettingsCommand command,
        CancellationToken cancellationToken) =>
        CmsActionResults.From(await settings.UpdateAsync(command, cancellationToken));
}
