using A.Square.InternalApi.Authorization;
using A.Square.InternalApi.Modules.Submissions.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace A.Square.InternalApi.Modules.Submissions.Api;

[ApiController]
[Route("api/internal/v1")]
public sealed class InternalSubmissionsController(
    ISubmissionManagementService service,
    ICurrentActorAccessor actorAccessor) : ControllerBase
{
    [HttpGet("career-applications")]
    [Authorize(Policy = InternalCapabilities.CareerApplicationRead)]
    public async Task<ActionResult<CareerApplicationPageDto>> ListCareerApplications(
        [FromQuery] SubmissionListQuery query,
        CancellationToken cancellationToken)
    {
        if (!ValidPage(query)) return BadRequest();
        var actor = await ActorAsync(cancellationToken);
        if (actor is null) return Unauthorized();
        var result = await service.ListCareerApplicationsAsync(query, actor, cancellationToken);
        return result.Error == SubmissionOperationError.None
            ? Ok(result.Value)
            : Problem(statusCode: StatusFor(result.Error), title: result.ErrorCode);
    }

    [HttpGet("career-applications/{id:guid}")]
    [Authorize(Policy = InternalCapabilities.CareerApplicationRead)]
    public async Task<ActionResult<CareerApplicationDetailDto>> GetCareerApplication(Guid id, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        if (actor is null) return Unauthorized();
        var result = await service.GetCareerApplicationAsync(id, actor, cancellationToken);
        return result.Error == SubmissionOperationError.None
            ? Ok(result.Value)
            : Problem(statusCode: StatusFor(result.Error), title: result.ErrorCode);
    }

    [HttpGet("career-applications/{id:guid}/cv")]
    [Authorize(Policy = InternalCapabilities.CareerApplicationRead)]
    public async Task<IActionResult> DownloadCareerCv(Guid id, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        if (actor is null) return Unauthorized();
        var result = await service.OpenCareerCvAsync(id, actor, cancellationToken);
        if (result.Error != SubmissionOperationError.None)
            return Problem(statusCode: StatusFor(result.Error), title: result.ErrorCode);
        Response.Headers.CacheControl = "no-store";
        Response.Headers.Pragma = "no-cache";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(result.Value!.Content, result.Value.ContentType, Path.GetFileName(result.Value.FileName), enableRangeProcessing: false);
    }

    [HttpPost("career-applications/{id:guid}/transitions")]
    [Authorize(Policy = InternalCapabilities.CareerApplicationManage)]
    public async Task<ActionResult<CareerApplicationDetailDto>> TransitionCareerApplication(
        Guid id,
        [FromBody] SubmissionTransitionCommand command,
        CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        if (actor is null) return Unauthorized();
        var result = await service.TransitionCareerApplicationAsync(id, command, actor, cancellationToken);
        return result.Error == SubmissionOperationError.None
            ? Ok(result.Value)
            : Problem(statusCode: StatusFor(result.Error), title: result.ErrorCode);
    }

    [HttpGet("service-requests")]
    [Authorize(Policy = InternalCapabilities.ServiceRequestRead)]
    public async Task<ActionResult<ServiceRequestPageDto>> ListServiceRequests(
        [FromQuery] SubmissionListQuery query,
        CancellationToken cancellationToken)
    {
        if (!ValidPage(query)) return BadRequest();
        var actor = await ActorAsync(cancellationToken);
        if (actor is null) return Unauthorized();
        var result = await service.ListServiceRequestsAsync(query, actor, cancellationToken);
        return result.Error == SubmissionOperationError.None
            ? Ok(result.Value)
            : Problem(statusCode: StatusFor(result.Error), title: result.ErrorCode);
    }

    [HttpGet("service-requests/{id:guid}")]
    [Authorize(Policy = InternalCapabilities.ServiceRequestRead)]
    public async Task<ActionResult<ServiceRequestDetailDto>> GetServiceRequest(Guid id, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        if (actor is null) return Unauthorized();
        var result = await service.GetServiceRequestAsync(id, actor, cancellationToken);
        return result.Error == SubmissionOperationError.None
            ? Ok(result.Value)
            : Problem(statusCode: StatusFor(result.Error), title: result.ErrorCode);
    }

    [HttpGet("service-requests/{id:guid}/attachments/{attachmentId:guid}")]
    [Authorize(Policy = InternalCapabilities.ServiceRequestRead)]
    public async Task<IActionResult> DownloadServiceAttachment(
        Guid id,
        Guid attachmentId,
        CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        if (actor is null) return Unauthorized();
        var result = await service.OpenServiceAttachmentAsync(id, attachmentId, actor, cancellationToken);
        if (result.Error != SubmissionOperationError.None)
            return Problem(statusCode: StatusFor(result.Error), title: result.ErrorCode);
        Response.Headers.CacheControl = "no-store";
        Response.Headers.Pragma = "no-cache";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(result.Value!.Content, result.Value.ContentType, Path.GetFileName(result.Value.FileName), enableRangeProcessing: false);
    }

    [HttpPost("service-requests/{id:guid}/transitions")]
    [Authorize(Policy = InternalCapabilities.ServiceRequestManage)]
    public async Task<ActionResult<ServiceRequestDetailDto>> TransitionServiceRequest(
        Guid id,
        [FromBody] SubmissionTransitionCommand command,
        CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        if (actor is null) return Unauthorized();
        var result = await service.TransitionServiceRequestAsync(id, command, actor, cancellationToken);
        return result.Error == SubmissionOperationError.None
            ? Ok(result.Value)
            : Problem(statusCode: StatusFor(result.Error), title: result.ErrorCode);
    }

    private async Task<SubmissionActorContext?> ActorAsync(CancellationToken cancellationToken)
    {
        var actor = await actorAccessor.GetCurrentAsync(cancellationToken);
        return actor is null
            ? null
            : new SubmissionActorContext(
                actor.TenantId,
                actor.ObjectId,
                actor.DisplayNameSnapshot ?? "Internal user",
                CorrelationId(),
                actor.BusinessRole.ToString(),
                actor.DepartmentIds,
                actor.IsAdministrationCommitteeMember,
                actor.WorkflowScopes.Select(scope => new SubmissionActorScope(
                    scope.ApplicationRole.ToString(),
                    scope.DepartmentId,
                    scope.ScopeGroupId)).ToArray());
    }

    private static bool ValidPage(SubmissionListQuery query) =>
        query.Page is >= 1 and <= 2_000_000
        && query.PageSize is >= 1 and <= 100
        && (query.Status is null || query.Status.Length <= 64)
        && (query.ReferenceCode is null || query.ReferenceCode.Length <= 64);

    private string CorrelationId() =>
        Guid.TryParse(Request.Headers["X-Correlation-ID"].FirstOrDefault(), out var correlationId)
            && correlationId != Guid.Empty
            ? correlationId.ToString("D")
            : Guid.NewGuid().ToString("D");

    private static int StatusFor(SubmissionOperationError error) => error switch
    {
        SubmissionOperationError.NotFound => StatusCodes.Status404NotFound,
        SubmissionOperationError.Conflict => StatusCodes.Status409Conflict,
        SubmissionOperationError.Forbidden => StatusCodes.Status403Forbidden,
        SubmissionOperationError.DependencyUnavailable => StatusCodes.Status503ServiceUnavailable,
        _ => StatusCodes.Status400BadRequest,
    };
}
