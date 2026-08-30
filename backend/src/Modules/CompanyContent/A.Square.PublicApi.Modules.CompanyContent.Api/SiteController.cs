using A.Square.PublicApi.Modules.CompanyContent.Application;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace A.Square.PublicApi.Modules.CompanyContent.Api;

[ApiController]
[Route("api/v1/site")]
public sealed class SiteController : ControllerBase
{
    private readonly IGetSiteProfileQuery _getSiteProfileQuery;

    public SiteController(IGetSiteProfileQuery getSiteProfileQuery)
    {
        _getSiteProfileQuery = getSiteProfileQuery;
    }

    [HttpGet]
    [ProducesResponseType(typeof(SiteProfileDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SiteProfileDto>> GetAsync(
        CancellationToken cancellationToken)
    {
        var profile = await _getSiteProfileQuery.ExecuteAsync(cancellationToken);
        if (profile is null)
        {
            return NotFound();
        }

        Response.GetTypedHeaders().CacheControl =
            PublicReadCacheHeaders.ForSharedMaxAge(TimeSpan.FromSeconds(60));

        return Ok(profile);
    }
}
