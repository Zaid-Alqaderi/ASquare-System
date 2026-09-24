using A.Square.InternalSystem.Website.Cms.Api.Contracts;
using A.Square.InternalSystem.Website.Cms.Application.Home;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace A.Square.InternalSystem.Website.Cms.Api.Controllers;

[Authorize]
[ServiceFilter(typeof(CmsContentAuthorizationFilter))]
[ApiController]
[Route("api/v1/cms/home")]
public sealed class CmsHomeController(
    IGetOrCreateHomeDraft getOrCreateHomeDraft,
    IUpdateHomeField updateHomeField,
    IUpdateHomeBlockField updateHomeBlockField,
    IPublishHome publishHome) : ControllerBase
{
    [HttpGet("draft")]
    public async Task<IActionResult> GetOrCreateDraftAsync(CancellationToken cancellationToken) =>
        CmsActionResults.From(await getOrCreateHomeDraft.ExecuteAsync(cancellationToken));

    [HttpPatch]
    public async Task<IActionResult> UpdateFieldAsync(
        [FromBody] CmsFieldUpdateRequest request,
        CancellationToken cancellationToken) =>
        CmsActionResults.From(
            await updateHomeField.ExecuteAsync(
                new UpdateHomeFieldCommand(
                    request.Field,
                    request.Value,
                    request.DraftRevisionId,
                    request.ExpectedRowVersion),
                cancellationToken));

    [HttpPatch("blocks/{blockKind}")]
    public async Task<IActionResult> UpdateBlockFieldAsync(
        string blockKind,
        [FromBody] CmsFieldUpdateRequest request,
        CancellationToken cancellationToken) =>
        CmsActionResults.From(
            await updateHomeBlockField.ExecuteAsync(
                new UpdateHomeBlockFieldCommand(
                    blockKind,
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
            await publishHome.ExecuteAsync(
                new PublishHomeCommand(request.DraftRevisionId, request.ExpectedRowVersion),
                cancellationToken));
}
