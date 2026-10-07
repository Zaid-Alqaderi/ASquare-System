using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Website.Submissions.Application.Ports;
using A.Square.InternalSystem.Website.Submissions.Application.Review;
using A.Square.InternalSystem.Website.Submissions.Application.ServiceManagement;
using A.Square.InternalSystem.Website.Submissions.Domain;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Website.Submissions.Infrastructure.Review;

/// <summary>
/// Reviewer status changes. Each change updates the business status, appends a status-history row and a Shared
/// Audit event in one transaction. The status write is guarded by the status (and workflow version) that was read,
/// so two reviewers racing on the same submission cannot both succeed.
/// </summary>
internal sealed class SubmissionReviewCommandHandler(
    IInternalSystemDbSession dbContext,
    ISubmissionAuditWriter auditWriter,
    ISubmissionReviewQueries queries,
    TimeProvider timeProvider) : ISubmissionReviewCommands
{
    public async Task<ServiceOperationResult<CareerApplicationDetailDto>> ChangeCareerApplicationStatusAsync(
        Guid id,
        ChangeSubmissionStatusCommand command,
        ServiceActor actor,
        CancellationToken cancellationToken)
    {
        var invalid = Validate<CareerApplicationDetailDto>(command, CareerApplicationBusinessStatuses.All);
        if (invalid is not null)
        {
            return invalid;
        }

        var row = await dbContext.Set<CareerApplication>().AsNoTracking()
            .Where(item =>
                item.Id == id
                && item.SecurityStatus == SubmissionSecurityStatuses.Clean
                && item.BusinessStatus != null)
            .SingleOrDefaultAsync(cancellationToken);
        if (row is null)
        {
            return Failure<CareerApplicationDetailDto>(ServiceOperationError.NotFound, SubmissionReviewErrorCodes.NotFound);
        }

        var previous = row.BusinessStatus!;
        var conflict = CheckPreconditions<CareerApplicationDetailDto>(previous, row.WorkflowVersion, command);
        if (conflict is not null)
        {
            return conflict;
        }

        var reviewerName = await ReadReviewerNameAsync(actor.EmployeeId, cancellationToken);
        var now = timeProvider.GetUtcNow();
        var reason = NormalizeReason(command.Reason);
        var newStatus = command.Status;
        var workflowVersion = row.WorkflowVersion;

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        var affected = await dbContext.Set<CareerApplication>()
            .Where(item => item.Id == id && item.WorkflowVersion == workflowVersion && item.BusinessStatus == previous)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(item => item.BusinessStatus, newStatus)
                    .SetProperty(item => item.WorkflowVersion, item => item.WorkflowVersion + 1),
                cancellationToken);
        if (affected == 0)
        {
            await transaction.RollbackAsync(cancellationToken);
            return Failure<CareerApplicationDetailDto>(
                ServiceOperationError.Conflict,
                SubmissionReviewErrorCodes.ConcurrencyConflict);
        }

        dbContext.Set<CareerApplicationStatusHistory>().Add(new CareerApplicationStatusHistory
        {
            Id = Guid.NewGuid(),
            CareerApplicationId = id,
            PreviousBusinessStatus = previous,
            NewBusinessStatus = newStatus,
            ChangedAt = now,
            ReviewerSubject = actor.EmployeeId.ToString("D"),
            ReviewerDisplaySnapshot = reviewerName,
            Reason = reason,
            CorrelationId = actor.CorrelationId.ToString("D"),
        });
        await AppendAuditAsync(
            SubmissionsAuditCodes.CareerApplicationStatusChanged,
            SubmissionsAuditCodes.ResourceTypeCareerApplication,
            id,
            actor,
            previous,
            newStatus,
            now,
            cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        var detail = await queries.GetCareerApplicationAsync(id, departmentScopeId: null, cancellationToken);
        return ServiceOperationResult<CareerApplicationDetailDto>.Success(detail!);
    }

    public async Task<ServiceOperationResult<ServiceRequestDetailDto>> ChangeServiceRequestStatusAsync(
        Guid id,
        ChangeSubmissionStatusCommand command,
        ServiceActor actor,
        CancellationToken cancellationToken)
    {
        var invalid = Validate<ServiceRequestDetailDto>(command, ServiceRequestBusinessStatuses.All);
        if (invalid is not null)
        {
            return invalid;
        }

        var row = await dbContext.Set<ServiceRequest>().AsNoTracking()
            .Where(item =>
                item.Id == id
                && item.SecurityStatus == SubmissionSecurityStatuses.Clean
                && item.BusinessStatus != null)
            .SingleOrDefaultAsync(cancellationToken);
        if (row is null)
        {
            return Failure<ServiceRequestDetailDto>(ServiceOperationError.NotFound, SubmissionReviewErrorCodes.NotFound);
        }

        var previous = row.BusinessStatus!;
        var conflict = CheckPreconditions<ServiceRequestDetailDto>(previous, row.WorkflowVersion, command);
        if (conflict is not null)
        {
            return conflict;
        }

        var reviewerName = await ReadReviewerNameAsync(actor.EmployeeId, cancellationToken);
        var now = timeProvider.GetUtcNow();
        var reason = NormalizeReason(command.Reason);
        var newStatus = command.Status;
        var workflowVersion = row.WorkflowVersion;

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        var affected = await dbContext.Set<ServiceRequest>()
            .Where(item => item.Id == id && item.WorkflowVersion == workflowVersion && item.BusinessStatus == previous)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(item => item.BusinessStatus, newStatus)
                    .SetProperty(item => item.WorkflowVersion, item => item.WorkflowVersion + 1),
                cancellationToken);
        if (affected == 0)
        {
            await transaction.RollbackAsync(cancellationToken);
            return Failure<ServiceRequestDetailDto>(
                ServiceOperationError.Conflict,
                SubmissionReviewErrorCodes.ConcurrencyConflict);
        }

        dbContext.Set<ServiceRequestStatusHistory>().Add(new ServiceRequestStatusHistory
        {
            Id = Guid.NewGuid(),
            ServiceRequestId = id,
            PreviousBusinessStatus = previous,
            NewBusinessStatus = newStatus,
            ChangedAt = now,
            ReviewerSubject = actor.EmployeeId.ToString("D"),
            ReviewerDisplaySnapshot = reviewerName,
            Reason = reason,
            CorrelationId = actor.CorrelationId.ToString("D"),
        });
        await AppendAuditAsync(
            SubmissionsAuditCodes.ServiceRequestStatusChanged,
            SubmissionsAuditCodes.ResourceTypeServiceRequest,
            id,
            actor,
            previous,
            newStatus,
            now,
            cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        var detail = await queries.GetServiceRequestAsync(id, departmentScopeId: null, cancellationToken);
        return ServiceOperationResult<ServiceRequestDetailDto>.Success(detail!);
    }

    public async Task<ServiceOperationResult<MeetingBookingDetailDto>> ChangeMeetingBookingStatusAsync(
        Guid id,
        ChangeSubmissionStatusCommand command,
        ServiceActor actor,
        CancellationToken cancellationToken)
    {
        var invalid = Validate<MeetingBookingDetailDto>(command, MeetingBookingBusinessStatuses.All);
        if (invalid is not null)
        {
            return invalid;
        }

        var row = await dbContext.Set<MeetingBooking>().AsNoTracking()
            .Where(item =>
                item.Id == id
                && item.SecurityStatus == SubmissionSecurityStatuses.Clean
                && item.BusinessStatus != null)
            .SingleOrDefaultAsync(cancellationToken);
        if (row is null)
        {
            return Failure<MeetingBookingDetailDto>(ServiceOperationError.NotFound, SubmissionReviewErrorCodes.NotFound);
        }

        var previous = row.BusinessStatus!;
        var conflict = CheckPreconditions<MeetingBookingDetailDto>(previous, workflowVersion: null, command);
        if (conflict is not null)
        {
            return conflict;
        }

        var reviewerName = await ReadReviewerNameAsync(actor.EmployeeId, cancellationToken);
        var now = timeProvider.GetUtcNow();
        var reason = NormalizeReason(command.Reason);
        var newStatus = command.Status;

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        var affected = await dbContext.Set<MeetingBooking>()
            .Where(item => item.Id == id && item.BusinessStatus == previous)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(item => item.BusinessStatus, newStatus),
                cancellationToken);
        if (affected == 0)
        {
            await transaction.RollbackAsync(cancellationToken);
            return Failure<MeetingBookingDetailDto>(
                ServiceOperationError.Conflict,
                SubmissionReviewErrorCodes.ConcurrencyConflict);
        }

        dbContext.Set<MeetingBookingStatusHistory>().Add(new MeetingBookingStatusHistory
        {
            Id = Guid.NewGuid(),
            MeetingBookingId = id,
            PreviousBusinessStatus = previous,
            NewBusinessStatus = newStatus,
            ChangedAt = now,
            ReviewerSubject = actor.EmployeeId.ToString("D"),
            ReviewerDisplaySnapshot = reviewerName,
            Reason = reason,
            CorrelationId = actor.CorrelationId.ToString("D"),
        });
        await AppendAuditAsync(
            SubmissionsAuditCodes.MeetingBookingStatusChanged,
            SubmissionsAuditCodes.ResourceTypeMeetingBooking,
            id,
            actor,
            previous,
            newStatus,
            now,
            cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        var detail = await queries.GetMeetingBookingAsync(id, cancellationToken);
        return ServiceOperationResult<MeetingBookingDetailDto>.Success(detail!);
    }

    private static ServiceOperationResult<T>? Validate<T>(
        ChangeSubmissionStatusCommand command,
        IReadOnlyList<string> allowedStatuses)
    {
        if (!allowedStatuses.Contains(command.Status, StringComparer.Ordinal)
            || command.Reason is { Length: > SubmissionReviewLimits.ReasonMaxLength })
        {
            return Failure<T>(ServiceOperationError.Validation, SubmissionReviewErrorCodes.Validation);
        }

        return null;
    }

    private static ServiceOperationResult<T>? CheckPreconditions<T>(
        string previousStatus,
        long? workflowVersion,
        ChangeSubmissionStatusCommand command)
    {
        if (string.Equals(previousStatus, command.Status, StringComparison.Ordinal))
        {
            return Failure<T>(ServiceOperationError.Conflict, SubmissionReviewErrorCodes.StatusUnchanged);
        }

        if (command.ExpectedWorkflowVersion is { } expected && expected != workflowVersion)
        {
            return Failure<T>(ServiceOperationError.Conflict, SubmissionReviewErrorCodes.ConcurrencyConflict);
        }

        return null;
    }

    private static string? NormalizeReason(string? reason) =>
        string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();

    private static ServiceOperationResult<T> Failure<T>(ServiceOperationError error, string code) =>
        ServiceOperationResult<T>.Failure(error, code);

    private async Task<string?> ReadReviewerNameAsync(Guid employeeId, CancellationToken cancellationToken) =>
        await dbContext.Set<Employee>().AsNoTracking()
            .Where(item => item.Id == employeeId)
            .Select(item => item.DisplayName)
            .SingleOrDefaultAsync(cancellationToken);

    private Task AppendAuditAsync(
        string actionCode,
        string resourceType,
        Guid resourceId,
        ServiceActor actor,
        string previousStatus,
        string newStatus,
        DateTimeOffset occurredAt,
        CancellationToken cancellationToken) =>
        auditWriter.RecordStatusChangedAsync(
            new SubmissionStatusChangedAudit(
                actionCode,
                resourceType,
                resourceId,
                actor.EmployeeId,
                actor.CorrelationId,
                previousStatus,
                newStatus,
                occurredAt),
            cancellationToken);
}
