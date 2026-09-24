using A.Square.InternalSystem.Website.Content.Application.Legal.GetLegalDocument;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;

namespace A.Square.InternalSystem.Website.Content.Api.Controllers;

[ApiController]
[AllowAnonymous]
[Route("api/v1/legal-documents")]
public sealed class LegalDocumentsController(IGetLegalDocument getLegalDocument) : ControllerBase
{
    [HttpGet("{kind}")]
    public async Task<IActionResult> GetByKindAsync(string kind, CancellationToken cancellationToken)
    {
        var document = await getLegalDocument.ExecuteAsync(kind, cancellationToken);
        return document is null ? NotFound() : Ok(document);
    }
}
