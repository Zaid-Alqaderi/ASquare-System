using A.Square.InternalSystem.Website.Cms.Api.Contracts;
using A.Square.InternalSystem.Website.Cms.Application.Company;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace A.Square.InternalSystem.Website.Cms.Api.Controllers;

[Authorize]
[ServiceFilter(typeof(CmsContentAuthorizationFilter))]
[ApiController]
[Route("api/v1/cms/company")]
public sealed class CmsCompanyController(
    IGetOrCreateCompanyDraft getOrCreateCompanyDraft,
    IUpdateCompanyField updateCompanyField,
    IUpdateCompanyValueField updateCompanyValueField,
    IPublishCompany publishCompany) : ControllerBase
{
    [HttpGet("draft")]
    public async Task<IActionResult> GetOrCreateDraftAsync(CancellationToken cancellationToken) =>
        CmsActionResults.From(await getOrCreateCompanyDraft.ExecuteAsync(cancellationToken));

    [HttpPatch]
    public async Task<IActionResult> UpdateFieldAsync(
        [FromBody] CmsFieldUpdateRequest request,
        CancellationToken cancellationToken) =>
        CmsActionResults.From(
            await updateCompanyField.ExecuteAsync(
                new UpdateCompanyFieldCommand(
                    request.Field,
                    request.Value,
                    request.DraftRevisionId,
                    request.ExpectedRowVersion),
                cancellationToken));

    [HttpPatch("values/{valueId:guid}")]
    public async Task<IActionResult> UpdateValueFieldAsync(
        Guid valueId,
        [FromBody] CmsFieldUpdateRequest request,
        CancellationToken cancellationToken) =>
        CmsActionResults.From(
            await updateCompanyValueField.ExecuteAsync(
                new UpdateCompanyValueFieldCommand(
                    valueId,
                    request.Field,
                    request.Value ?? string.Empty,
                    request.DraftRevisionId,
                    request.ExpectedRowVersion),
                cancellationToken));

    [HttpPost("publish")]
    public async Task<IActionResult> PublishAsync(
        [FromBody] CmsPublishRequest request,
        CancellationToken cancellationToken) =>
        CmsActionResults.From(
            await publishCompany.ExecuteAsync(
                new PublishCompanyCommand(request.DraftRevisionId, request.ExpectedRowVersion),
                cancellationToken));
}
