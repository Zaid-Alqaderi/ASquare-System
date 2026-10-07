using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Website.Submissions.Application.Review;
using A.Square.InternalSystem.Website.Submissions.Application.ServiceManagement;
using A.Square.InternalSystem.Website.Submissions.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace A.Square.InternalSystem.Website.Submissions.Api.Controllers;

/// <summary>
/// Career application review for the CEO, global Administration, and Administration Committee (committee access is
/// read-only), plus a department head for applications against opportunities owned by their own department (also
/// read-only).
/// </summary>
[ApiController]
[Authorize(Policy = InternalAuthorizationPolicies.AuthenticatedInternalUser)]
[Route("api/v1/submissions/career-applications")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CareerApplicationReviewController(
    ISubmissionReviewQueries queries,
    ISubmissionReviewCommands commands,
    IExternalRequestIdentityAccessor identityAccessor,
    ICurrentEmployeeContextResolver employeeResolver) : SubmissionReviewControllerBase(identityAccessor, employeeResolver)
{
    [HttpGet]
    [ProducesResponseType(typeof(SubmissionPage<CareerApplicationListItemDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListAsync(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = SubmissionReviewLimits.DefaultPageSize,
        [FromQuery] string? status = null,
        [FromQuery] DateTimeOffset? from = null,
        [FromQuery] DateTimeOffset? to = null,
        [FromQuery] Guid? departmentId = null,
        CancellationToken cancellationToken = default)
    {
        var caller = await RequireBusinessSubmissionReviewerAsync(cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        if (!TryBuildListQuery(
                page, pageSize, status, from, to, CareerApplicationBusinessStatuses.All, out var query, out var failure, departmentId))
        {
            return failure!;
        }

        return Ok(await queries.ListCareerApplicationsAsync(query, caller.DepartmentScopeId, cancellationToken));
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(CareerApplicationDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var caller = await RequireBusinessSubmissionReviewerAsync(cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        var detail = await queries.GetCareerApplicationAsync(id, caller.DepartmentScopeId, cancellationToken);
        return detail is null ? NotFoundFailure() : Ok(detail);
    }

    [HttpPost("{id:guid}/status")]
    [ProducesResponseType(typeof(CareerApplicationDetailDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> ChangeStatusAsync(
        Guid id,
        [FromBody] ChangeVersionedSubmissionStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        var caller = await RequireBusinessSubmissionManagerAsync(cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        if (string.IsNullOrWhiteSpace(request.Status))
        {
            return ValidationFailure("status is required.");
        }

        if (request.Reason is { Length: > SubmissionReviewLimits.ReasonMaxLength })
        {
            return ValidationFailure($"reason must be at most {SubmissionReviewLimits.ReasonMaxLength} characters.");
        }

        var result = await commands.ChangeCareerApplicationStatusAsync(
            id,
            new ChangeSubmissionStatusCommand(request.Status.Trim(), request.Reason, request.ExpectedWorkflowVersion),
            caller.Actor!,
            cancellationToken);
        return result.Error == ServiceOperationError.None
            ? Ok(result.Value)
            : Failure(result);
    }

    /// <summary>Downloads the applicant's CV. Only a file that passed the malware scan is served.</summary>
    [HttpGet("{id:guid}/cv")]
    [ProducesResponseType(typeof(FileStreamResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DownloadCvAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var caller = await RequireBusinessSubmissionReviewerAsync(cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        var result = await queries.OpenCareerApplicationCvAsync(id, caller.DepartmentScopeId, cancellationToken);
        return result.Value is { } download ? Download(download) : Failure(result);
    }
}
