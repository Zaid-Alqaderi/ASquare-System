using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Domain.Abstractions.Authorization;
using A.Square.InternalSystem.Website.Submissions.Application.Review;
using A.Square.InternalSystem.Website.Submissions.Application.ServiceManagement;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;

namespace A.Square.InternalSystem.Website.Submissions.Api.Controllers;

/// <summary>
/// Shared plumbing for the reviewer endpoints. Career applications and service requests additionally grant active
/// global Administration the full review/status-management authority ratified by D-049, and grant a department
/// head read-only access scoped to their own department's submissions (status changes stay restricted to
/// CEO/global Administration). A department's plain employees (non-heads) get no access at all - only CEO, global
/// Administration, the Administration Committee, and that department's head may view these submissions; meeting
/// bookings retain the CEO/Administration-Committee read and CEO-only status rules.
/// </summary>
public abstract class SubmissionReviewControllerBase(
    IExternalRequestIdentityAccessor identityAccessor,
    ICurrentEmployeeContextResolver employeeResolver) : ControllerBase
{
    protected Task<(ServiceActor? Actor, Guid? DepartmentScopeId, IActionResult? Failure)> RequireReviewerAsync(
        CancellationToken cancellationToken) =>
        RequireAuthorizedEmployeeAsync(
            requireCeo: false, allowGlobalAdministration: false, allowDepartmentHead: false, allowDepartmentEmployee: false, cancellationToken);

    /// <summary>
    /// CEO, global Administration and Administration Committee see every submission; a department head sees only
    /// submissions scoped to their own department (<c>DepartmentScopeId</c> is non-null in that case). A plain
    /// employee (not a department head) is never granted access here - only the roles above may view submissions.
    /// </summary>
    protected Task<(ServiceActor? Actor, Guid? DepartmentScopeId, IActionResult? Failure)> RequireBusinessSubmissionReviewerAsync(
        CancellationToken cancellationToken) =>
        RequireAuthorizedEmployeeAsync(
            requireCeo: false, allowGlobalAdministration: true, allowDepartmentHead: true, allowDepartmentEmployee: false, cancellationToken);

    protected Task<(ServiceActor? Actor, Guid? DepartmentScopeId, IActionResult? Failure)> RequireBusinessSubmissionManagerAsync(
        CancellationToken cancellationToken) =>
        RequireAuthorizedEmployeeAsync(
            requireCeo: true, allowGlobalAdministration: true, allowDepartmentHead: false, allowDepartmentEmployee: false, cancellationToken);

    protected Task<(ServiceActor? Actor, Guid? DepartmentScopeId, IActionResult? Failure)> RequireStatusManagerAsync(
        CancellationToken cancellationToken) =>
        RequireAuthorizedEmployeeAsync(
            requireCeo: true, allowGlobalAdministration: false, allowDepartmentHead: false, allowDepartmentEmployee: false, cancellationToken);

    private async Task<(ServiceActor? Actor, Guid? DepartmentScopeId, IActionResult? Failure)> RequireAuthorizedEmployeeAsync(
        bool requireCeo,
        bool allowGlobalAdministration,
        bool allowDepartmentHead,
        bool allowDepartmentEmployee,
        CancellationToken cancellationToken)
    {
        var identity = await identityAccessor.ReadAsync(cancellationToken);
        if (!identity.IsAuthenticated)
        {
            return (null, null, Problem(
                statusCode: StatusCodes.Status401Unauthorized,
                title: "ASQ-UNAUTHENTICATED",
                detail: "Authentication required."));
        }

        var employee = await employeeResolver.ResolveAsync(identity, cancellationToken);
        if (employee is null || !string.Equals(employee.EmploymentStatus, "Active", StringComparison.Ordinal))
        {
            return (null, null, Problem(
                statusCode: StatusCodes.Status403Forbidden,
                title: "ASQ-FORBIDDEN",
                detail: "An active employee is required."));
        }

        var isCeo = employee.Roles.Any(role =>
            string.Equals(role.RoleCode, RoleCodes.CEO, StringComparison.Ordinal));
        var isAdministrationCommitteeMember = employee.OrganizationalGroups.Any(group =>
            string.Equals(group.GroupCode, OrganizationalGroupCodes.AdministrationCommittee, StringComparison.Ordinal));
        var isGlobalAdministration = employee.Roles.Any(role =>
            string.Equals(role.RoleCode, RoleCodes.Administration, StringComparison.Ordinal) &&
            role.ScopeDepartmentId is null);
        var headOfDepartmentScopeId = employee.ActiveDepartmentId is { } activeDepartmentId &&
            employee.Roles.Any(role =>
                string.Equals(role.RoleCode, RoleCodes.HeadOfDepartment, StringComparison.Ordinal) &&
                role.ScopeDepartmentId == activeDepartmentId)
            ? activeDepartmentId
            : (Guid?)null;
        var isDepartmentHead = headOfDepartmentScopeId is not null;
        var isDepartmentEmployee = !isDepartmentHead && employee.ActiveDepartmentId is not null;
        var allowed = isCeo ||
            (allowGlobalAdministration && isGlobalAdministration) ||
            (!requireCeo && isAdministrationCommitteeMember) ||
            (!requireCeo && allowDepartmentHead && isDepartmentHead) ||
            (!requireCeo && allowDepartmentEmployee && isDepartmentEmployee);
        if (!allowed)
        {
            return (null, null, Problem(
                statusCode: StatusCodes.Status403Forbidden,
                title: "ASQ-FORBIDDEN",
                detail: requireCeo
                    ? allowGlobalAdministration
                        ? "Only the CEO or active global Administration may change this submission status."
                        : "Only the CEO may change submission status."
                    : "Submission review access is required."));
        }

        // Unrestricted reviewers see every submission; a department head or that department's plain employee is
        // scoped to their own department only.
        var departmentScopeId = isCeo || isGlobalAdministration || isAdministrationCommitteeMember
            ? null
            : headOfDepartmentScopeId ?? (allowDepartmentEmployee ? employee.ActiveDepartmentId : null);

        return (new ServiceActor(employee.EmployeeId, ReadCorrelationId()), departmentScopeId, null);
    }

    protected bool TryBuildListQuery(
        int page,
        int pageSize,
        string? status,
        DateTimeOffset? from,
        DateTimeOffset? to,
        IReadOnlyList<string> allowedStatuses,
        out SubmissionListQuery query,
        out IActionResult? failure,
        Guid? departmentId = null)
    {
        query = default!;
        failure = null;

        if (page < 1)
        {
            failure = ValidationFailure("page must be an integer greater than or equal to 1.");
            return false;
        }

        if (pageSize is < 1 or > SubmissionReviewLimits.MaxPageSize)
        {
            failure = ValidationFailure($"pageSize must be an integer between 1 and {SubmissionReviewLimits.MaxPageSize}.");
            return false;
        }

        var normalizedStatus = string.IsNullOrWhiteSpace(status) ? null : status.Trim();
        if (normalizedStatus is not null && !allowedStatuses.Contains(normalizedStatus, StringComparer.Ordinal))
        {
            failure = ValidationFailure($"status must be one of: {string.Join(", ", allowedStatuses)}.");
            return false;
        }

        if (from is not null && to is not null && from >= to)
        {
            failure = ValidationFailure("from must be earlier than to.");
            return false;
        }

        query = new SubmissionListQuery(
            page,
            pageSize,
            normalizedStatus,
            from?.ToUniversalTime(),
            to?.ToUniversalTime(),
            departmentId);
        return true;
    }

    protected IActionResult ValidationFailure(string detail) =>
        Problem(statusCode: StatusCodes.Status400BadRequest, title: SubmissionReviewErrorCodes.Validation, detail: detail);

    protected IActionResult NotFoundFailure() =>
        Problem(
            statusCode: StatusCodes.Status404NotFound,
            title: SubmissionReviewErrorCodes.NotFound,
            detail: "Submission was not found.");

    protected IActionResult Failure<T>(ServiceOperationResult<T> result) =>
        result.Error switch
        {
            ServiceOperationError.NotFound => NotFoundFailure(),
            ServiceOperationError.Validation => ValidationFailure("The request is not valid for this submission."),
            ServiceOperationError.Conflict => Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: result.ErrorCode,
                detail: result.ErrorCode == SubmissionReviewErrorCodes.StatusUnchanged
                    ? "The submission already has that status."
                    : "The submission was modified by another request."),
            ServiceOperationError.DependencyUnavailable => Problem(
                statusCode: StatusCodes.Status503ServiceUnavailable,
                title: SubmissionReviewErrorCodes.DependencyUnavailable,
                detail: "File storage is temporarily unavailable."),
            _ => Problem(
                statusCode: StatusCodes.Status500InternalServerError,
                title: "ASQ-INTERNAL",
                detail: "Unexpected submission outcome."),
        };

    protected IActionResult Download(SubmissionFileDownload download)
    {
        Response.Headers.CacheControl = "no-store";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        var contentType = MediaTypeHeaderValue.TryParse(download.ContentType, out var parsed)
            ? parsed.MediaType.Value ?? "application/octet-stream"
            : "application/octet-stream";
        return File(download.Content, contentType, download.FileName, enableRangeProcessing: false);
    }

    private Guid ReadCorrelationId() =>
        Request.Headers.TryGetValue("X-Correlation-Id", out var values)
        && Guid.TryParse(values.FirstOrDefault(), out var correlationId)
        && correlationId != Guid.Empty
            ? correlationId
            : Guid.NewGuid();
}

public sealed class ChangeSubmissionStatusRequest
{
    public string? Status { get; set; }

    public string? Reason { get; set; }
}

public sealed class ChangeVersionedSubmissionStatusRequest
{
    public string? Status { get; set; }

    public string? Reason { get; set; }

    /// <summary>Optional: the <c>workflowVersion</c> the reviewer last saw. A mismatch answers 409.</summary>
    public long? ExpectedWorkflowVersion { get; set; }
}
