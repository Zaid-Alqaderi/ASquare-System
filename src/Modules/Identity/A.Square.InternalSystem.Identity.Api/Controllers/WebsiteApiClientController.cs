using A.Square.InternalSystem.Identity.Application.MachineClients.WebsiteApiClient;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace A.Square.InternalSystem.Identity.Api.Controllers;

/// <summary>
/// Main Website panel: the public site's machine client (<c>main-website-api</c>). Shows client id, status and when it was
/// last rotated; never returns a stored secret. A rotation returns the NEW secret exactly once so it can be handed to the
/// BFF. Authorization matches frontend <c>canAccessWebsites</c> (CEO or company-wide Administration).
/// </summary>
[Authorize]
[ServiceFilter(typeof(WebsitePanelAuthorizationFilter))]
[ApiController]
[Route("api/internal/v1/website/api-client")]
public sealed class WebsiteApiClientController(IManageWebsiteApiClient client) : ControllerBase
{
    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult> GetAsync(CancellationToken cancellationToken) =>
        this.From(await client.GetAsync(cancellationToken));

    [HttpPost("rotate")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult> RotateAsync(CancellationToken cancellationToken) =>
        this.From(await client.RotateAsync(cancellationToken));

    [HttpPost("revoke-previous")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult> RevokePreviousAsync(CancellationToken cancellationToken) =>
        this.From(await client.RevokePreviousAsync(cancellationToken));
}
