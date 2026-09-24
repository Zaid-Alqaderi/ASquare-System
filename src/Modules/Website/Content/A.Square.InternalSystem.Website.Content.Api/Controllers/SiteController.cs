using A.Square.InternalSystem.Website.Content.Application.Site.GetSiteProfile;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;

namespace A.Square.InternalSystem.Website.Content.Api.Controllers;

[ApiController]
[AllowAnonymous]
[Route("api/v1/site")]
public sealed class SiteController(IGetSiteProfile getSiteProfile) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAsync(CancellationToken cancellationToken)
    {
        var profile = await getSiteProfile.ExecuteAsync(cancellationToken);
        return profile is null ? NotFound() : Ok(profile);
    }
}
