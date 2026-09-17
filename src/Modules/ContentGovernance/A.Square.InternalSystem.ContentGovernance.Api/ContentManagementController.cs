using A.Square.InternalSystem.Authorization;
using A.Square.InternalSystem.ContentGovernance.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace A.Square.InternalSystem.ContentGovernance.Api;

[ApiController]
[Route("api/v1/content")]
public sealed class ContentManagementController(
    IContentManagementService contentManagement,
    ICurrentActorAccessor currentActor) : ControllerBase
{
    [HttpGet("site")]
    [Authorize(Policy = InternalCapabilities.ContentReadInternal)]
    public async Task<IActionResult> GetSite(CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        return actor is null
            ? Forbid()
            : ToActionResult(await contentManagement.GetSiteAsync(actor, cancellationToken));
    }

    [HttpGet("site/history")]
    [Authorize(Policy = InternalCapabilities.ContentReadInternal)]
    public async Task<IActionResult> GetSiteHistory(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25,
        CancellationToken cancellationToken = default)
    {
        if (Request.Query["page"].Count > 1 || Request.Query["pageSize"].Count > 1)
        {
            return ProblemResult(400, "ASQ-CONTENT-VALIDATION");
        }

        var actor = await ActorAsync(cancellationToken);
        return actor is null
            ? Forbid()
            : ToActionResult(
                await contentManagement.GetSiteHistoryAsync(page, pageSize, actor, cancellationToken));
    }

    [HttpPost("site/drafts")]
    [Authorize(Policy = InternalCapabilities.ContentManage)]
    public async Task<IActionResult> SaveSiteDraft(
        [FromBody] SaveSiteDraftRequest request,
        CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        if (actor is null)
        {
            return Forbid();
        }

        if (request.Content is null)
        {
            return ProblemResult(400, "ASQ-CONTENT-VALIDATION");
        }

        var content = request.Content;
        var command = new SaveSiteDraftCommand(
            request.ExpectedVersion,
            content.Name,
            content.Tagline,
            content.Definition,
            content.Story,
            content.Vision,
            content.HomeHeroHeadline,
            content.HomeHeroBody,
            content.HomeBlocks,
            content.Values);
        return ToActionResult(
            await contentManagement.SaveSiteDraftAsync(command, actor, cancellationToken));
    }

    [HttpPost("site/restores")]
    [Authorize(Policy = InternalCapabilities.ContentManage)]
    public async Task<IActionResult> RestoreSite(
        [FromBody] RestoreContentCommand command,
        CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        return actor is null
            ? Forbid()
            : ToActionResult(
                await contentManagement.RestoreSiteDraftAsync(command, actor, cancellationToken));
    }

    [HttpPost("site/publish")]
    [Authorize(Policy = InternalCapabilities.ContentManage)]
    public async Task<IActionResult> PublishSite(
        [FromBody] PublishContentCommand command,
        CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        return actor is null
            ? Forbid()
            : ToActionResult(await contentManagement.PublishSiteAsync(command, actor, cancellationToken));
    }

    [HttpPost("site/unpublish")]
    [Authorize(Policy = InternalCapabilities.ContentManage)]
    public async Task<IActionResult> UnpublishSite(
        [FromBody] UnpublishContentCommand command,
        CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        return actor is null
            ? Forbid()
            : ToActionResult(await contentManagement.UnpublishSiteAsync(command, actor, cancellationToken));
    }

    [HttpGet("departments/{departmentId:guid}")]
    [Authorize(Policy = InternalCapabilities.ContentReadInternal)]
    public async Task<IActionResult> GetDepartment(
        Guid departmentId,
        CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        return actor is null
            ? Forbid()
            : ToActionResult(await contentManagement.GetDepartmentAsync(departmentId, actor, cancellationToken));
    }

    [HttpPost("departments/{departmentId:guid}/drafts")]
    [Authorize(Policy = InternalCapabilities.ContentManage)]
    public async Task<IActionResult> SaveDepartmentDraft(
        Guid departmentId,
        [FromBody] SaveDepartmentDraftRequest request,
        CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        if (actor is null)
        {
            return Forbid();
        }

        if (request.Content is null)
        {
            return ProblemResult(400, "ASQ-CONTENT-VALIDATION");
        }

        var content = request.Content;
        var command = new SaveDepartmentDraftCommand(
            request.ExpectedVersion,
            content.Name,
            content.Summary,
            content.Description,
            content.Tagline,
            content.ShortDescription,
            content.ListingTitle,
            content.ListingBody,
            content.LeadershipParagraph,
            content.Features);
        return ToActionResult(
            await contentManagement.SaveDepartmentDraftAsync(
                departmentId,
                command,
                actor,
                cancellationToken));
    }

    [HttpPost("departments/{departmentId:guid}/restores")]
    [Authorize(Policy = InternalCapabilities.ContentManage)]
    public async Task<IActionResult> RestoreDepartment(
        Guid departmentId,
        [FromBody] RestoreContentCommand command,
        CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        return actor is null
            ? Forbid()
            : ToActionResult(
                await contentManagement.RestoreDepartmentDraftAsync(
                    departmentId,
                    command,
                    actor,
                    cancellationToken));
    }

    [HttpPost("departments/{departmentId:guid}/publish")]
    [Authorize(Policy = InternalCapabilities.ContentManage)]
    public async Task<IActionResult> PublishDepartment(
        Guid departmentId,
        [FromBody] PublishContentCommand command,
        CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        return actor is null
            ? Forbid()
            : ToActionResult(
                await contentManagement.PublishDepartmentAsync(
                    departmentId,
                    command,
                    actor,
                    cancellationToken));
    }

    [HttpPost("departments/{departmentId:guid}/unpublish")]
    [Authorize(Policy = InternalCapabilities.ContentManage)]
    public async Task<IActionResult> UnpublishDepartment(
        Guid departmentId,
        [FromBody] UnpublishContentCommand command,
        CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        return actor is null
            ? Forbid()
            : ToActionResult(
                await contentManagement.UnpublishDepartmentAsync(
                    departmentId,
                    command,
                    actor,
                    cancellationToken));
    }

    [HttpGet("catalogs/{catalogType}")]
    [Authorize(Policy = InternalCapabilities.ContentReadInternal)]
    public async Task<IActionResult> GetCatalog(
        string catalogType,
        CancellationToken cancellationToken)
    {
        if (!TryParseCatalog(catalogType, out var kind)) return NotFound();
        var actor = await ActorAsync(cancellationToken);
        return actor is null
            ? Forbid()
            : ToActionResult(await contentManagement.GetCatalogAsync(kind, actor, cancellationToken));
    }

    [HttpPost("catalogs/{catalogType}/drafts")]
    [Authorize(Policy = InternalCapabilities.ContentManage)]
    public async Task<IActionResult> SaveCatalogDraft(
        string catalogType,
        [FromBody] SaveCatalogDraftRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryParseCatalog(catalogType, out var kind))
        {
            return NotFound();
        }

        var actor = await ActorAsync(cancellationToken);
        return actor is null
            ? Forbid()
            : ToActionResult(
                await contentManagement.SaveCatalogDraftAsync(
                    kind,
                    new SaveCatalogDraftCommand(request.ExpectedVersion, request.SubjectIds),
                    actor,
                    cancellationToken));
    }

    [HttpPost("catalogs/{catalogType}/publish")]
    [Authorize(Policy = InternalCapabilities.ContentManage)]
    public async Task<IActionResult> PublishCatalog(
        string catalogType,
        [FromBody] PublishContentCommand command,
        CancellationToken cancellationToken)
    {
        if (!TryParseCatalog(catalogType, out var kind))
        {
            return NotFound();
        }

        var actor = await ActorAsync(cancellationToken);
        return actor is null
            ? Forbid()
            : ToActionResult(
                await contentManagement.PublishCatalogAsync(
                    kind,
                    command,
                    actor,
                    cancellationToken));
    }

    private async ValueTask<ContentActorContext?> ActorAsync(CancellationToken cancellationToken)
    {
        var actor = await currentActor.GetCurrentAsync(cancellationToken);
        return actor is null
            ? null
            : new ContentActorContext(
                actor.TenantId,
                actor.ObjectId,
                Guid.NewGuid(),
                actor.BusinessRole.ToString(),
                actor.DepartmentIds,
                actor.IsAdministrationCommitteeMember,
                actor.DisplayNameSnapshot);
    }

    private IActionResult ToActionResult<T>(ContentOperationResult<T> result) => result.Error switch
    {
        ContentOperationError.None => Ok(result.Value),
        ContentOperationError.NotFound => ProblemResult(404, result.ErrorCode!),
        ContentOperationError.Validation => ProblemResult(400, result.ErrorCode!),
        ContentOperationError.Conflict => ProblemResult(409, result.ErrorCode!),
        ContentOperationError.Forbidden => ProblemResult(403, result.ErrorCode!),
        ContentOperationError.DependencyUnavailable => ProblemResult(503, result.ErrorCode!),
        _ => ProblemResult(500, "ASQ-INTERNAL-ERROR"),
    };

    private ObjectResult ProblemResult(int statusCode, string errorCode)
    {
        var details = new ProblemDetails
        {
            Status = statusCode,
            Title = statusCode switch
            {
                400 => "The request is invalid.",
                404 => "The requested resource was not found.",
                403 => "The current account is not authorized for this operation.",
                409 => "The request conflicts with current state.",
                503 => "A required dependency is unavailable.",
                _ => "An unexpected error occurred.",
            },
        };
        details.Extensions["errorCode"] = errorCode;
        details.Extensions["traceId"] = HttpContext.TraceIdentifier;
        return StatusCode(statusCode, details);
    }

    private static bool TryParseCatalog(string value, out ContentCatalogKind kind)
    {
        kind = value switch
        {
            "departments" => ContentCatalogKind.Departments,
            "contacts" => ContentCatalogKind.Contacts,
            _ => default,
        };
        return kind != default;
    }
}
