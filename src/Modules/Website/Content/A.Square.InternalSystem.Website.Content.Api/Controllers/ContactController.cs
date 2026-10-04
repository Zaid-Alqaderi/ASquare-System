using A.Square.InternalSystem.Website.Content.Application.Contact.GetContactPage;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;

namespace A.Square.InternalSystem.Website.Content.Api.Controllers;

[ApiController]
[AllowAnonymous]
[Route("api/v1/contact")]
public sealed class ContactController(IGetContactPage getContactPage) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAsync(CancellationToken cancellationToken)
    {
        var page = await getContactPage.ExecuteAsync(cancellationToken);
        return page is null ? NotFound() : Ok(page);
    }
}
