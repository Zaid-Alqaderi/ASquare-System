using A.Square.InternalSystem.Website.Content.Application.Home.GetHomeContent;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;

namespace A.Square.InternalSystem.Website.Content.Api.Controllers;

[ApiController]
[AllowAnonymous]
[Route("api/v1/home")]
public sealed class HomeController(IGetHomeContent getHomeContent) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAsync(CancellationToken cancellationToken)
    {
        var content = await getHomeContent.ExecuteAsync(cancellationToken);
        return content is null ? NotFound() : Ok(content);
    }
}
