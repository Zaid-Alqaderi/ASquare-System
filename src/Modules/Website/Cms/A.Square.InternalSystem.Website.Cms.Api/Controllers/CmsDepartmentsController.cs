using A.Square.InternalSystem.Website.Cms.Api.Contracts;
using A.Square.InternalSystem.Website.Cms.Application.Departments;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace A.Square.InternalSystem.Website.Cms.Api.Controllers;

[Authorize]
[ServiceFilter(typeof(CmsContentAuthorizationFilter))]
[ApiController]
[Route("api/v1/cms/departments/{publicRouteKey}")]
public sealed class CmsDepartmentsController(
    IGetOrCreateDepartmentDraft getOrCreateDepartmentDraft,
    IUpdateDepartmentField updateDepartmentField,
    IUpdateDepartmentFeatureField updateDepartmentFeatureField,
    IPublishDepartment publishDepartment) : ControllerBase
{
    [HttpGet("draft")]
    public async Task<IActionResult> GetOrCreateDraftAsync(
        string publicRouteKey,
        CancellationToken cancellationToken) =>
        CmsActionResults.From(await getOrCreateDepartmentDraft.ExecuteAsync(publicRouteKey, cancellationToken));

    [HttpPatch]
    public async Task<IActionResult> UpdateFieldAsync(
        string publicRouteKey,
        [FromBody] CmsFieldUpdateRequest request,
        CancellationToken cancellationToken) =>
        CmsActionResults.From(
            await updateDepartmentField.ExecuteAsync(
                new UpdateDepartmentFieldCommand(
                    publicRouteKey,
                    request.Field,
                    request.Value,
                    request.DraftRevisionId,
                    request.ExpectedRowVersion),
                cancellationToken));

    [HttpPatch("features/{featureId:guid}")]
    public async Task<IActionResult> UpdateFeatureFieldAsync(
        string publicRouteKey,
        Guid featureId,
        [FromBody] CmsFieldUpdateRequest request,
        CancellationToken cancellationToken) =>
        CmsActionResults.From(
            await updateDepartmentFeatureField.ExecuteAsync(
                new UpdateDepartmentFeatureFieldCommand(
                    publicRouteKey,
                    featureId,
                    request.Field,
                    request.Value,
                    request.DraftRevisionId,
                    request.ExpectedRowVersion),
                cancellationToken));

    [HttpPost("publish")]
    public async Task<IActionResult> PublishAsync(
        string publicRouteKey,
        [FromBody] CmsPublishRequest request,
        CancellationToken cancellationToken) =>
        CmsActionResults.From(
            await publishDepartment.ExecuteAsync(
                new PublishDepartmentCommand(
                    publicRouteKey,
                    request.DraftRevisionId,
                    request.ExpectedRowVersion),
                cancellationToken));
}
