using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Website.Submissions.Application.Review;
using A.Square.InternalSystem.Website.Submissions.Application.ServiceManagement;
using A.Square.InternalSystem.Website.Submissions.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace A.Square.InternalSystem.Website.Submissions.Api.Controllers;

/// <summary>Meeting booking review for the CEO and Administration Committee; status changes are CEO-only.</summary>
[ApiController]
[Authorize(Policy = InternalAuthorizationPolicies.AuthenticatedInternalUser)]
[Route("api/v1/submissions/meeting-bookings")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MeetingBookingReviewController(
    ISubmissionReviewQueries queries,
    ISubmissionReviewCommands commands,
    IExternalRequestIdentityAccessor identityAccessor,
    ICurrentEmployeeContextResolver employeeResolver) : SubmissionReviewControllerBase(identityAccessor, employeeResolver)
{
    [HttpGet]
    [ProducesResponseType(typeof(SubmissionPage<MeetingBookingListItemDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListAsync(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = SubmissionReviewLimits.DefaultPageSize,
        [FromQuery] string? status = null,
        [FromQuery] DateTimeOffset? from = null,
        [FromQuery] DateTimeOffset? to = null,
        CancellationToken cancellationToken = default)
    {
        var caller = await RequireReviewerAsync(cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        if (!TryBuildListQuery(page, pageSize, status, from, to, MeetingBookingBusinessStatuses.All, out var query, out var failure))
        {
            return failure!;
        }

        return Ok(await queries.ListMeetingBookingsAsync(query, cancellationToken));
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(MeetingBookingDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var caller = await RequireReviewerAsync(cancellationToken);
        if (caller.Failure is not null)
        {
            return caller.Failure;
        }

        var detail = await queries.GetMeetingBookingAsync(id, cancellationToken);
        return detail is null ? NotFoundFailure() : Ok(detail);
    }

    [HttpPost("{id:guid}/status")]
    [ProducesResponseType(typeof(MeetingBookingDetailDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> ChangeStatusAsync(
        Guid id,
        [FromBody] ChangeSubmissionStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        var caller = await RequireStatusManagerAsync(cancellationToken);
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

        var result = await commands.ChangeMeetingBookingStatusAsync(
            id,
            new ChangeSubmissionStatusCommand(request.Status.Trim(), request.Reason, null),
            caller.Actor!,
            cancellationToken);
        return result.Error == ServiceOperationError.None
            ? Ok(result.Value)
            : Failure(result);
    }
}
