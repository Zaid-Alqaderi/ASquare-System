using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Leave.Application;
using A.Square.InternalSystem.Leave.Domain;
using A.Square.InternalSystem.SharedAudit.Domain;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Persistence;

public sealed class DatabaseLeaveCommandService(
    InternalSystemDbContext database,
    ISharedAuditEventWriter auditWriter,
    TimeProvider timeProvider) : ILeaveCommandService
{
    public async Task<LeaveCreateResult> CreateAsync(
        CurrentEmployeeAuthorizationContext caller,
        LeaveCreateDocument document,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);

        if (LeaveAuthorization.IsCeo(caller))
        {
            await AppendDeniedAsync(caller.EmployeeId, LeaveAuditCodes.LeaveCreateDenied, null, cancellationToken);
            await database.SaveChangesAsync(cancellationToken);
            return new LeaveCreateResult.Denied();
        }

        var now = timeProvider.GetUtcNow();
        var requiredStages = LeaveAuthorization.ResolveRequiredStages(caller);
        var departmentId = caller.ActiveDepartmentId;
        var requestId = Guid.NewGuid();

        LeaveRequest request;
        try
        {
            request = LeaveRequest.Create(
                requestId,
                caller.EmployeeId,
                departmentId,
                document.LeaveType,
                document.StartDate,
                document.EndDate,
                document.Reason,
                requiredStages,
                Guid.NewGuid(),
                now);
        }
        catch (ArgumentException exception)
        {
            return new LeaveCreateResult.ValidationFailed(exception.Message);
        }

        database.LeaveRequests.Add(request);
        var after = LeaveAuditSnapshots.BuildSafeLeaveSnapshot(request);
        try
        {
            await auditWriter.AppendAsync(
                new SharedAuditEventAppendRequest(
                    Guid.NewGuid(),
                    caller.EmployeeId,
                    LeaveAuditCodes.ModuleCode,
                    LeaveAuditCodes.LeaveCreated,
                    LeaveAuditCodes.ResourceType,
                    requestId,
                    SharedAuditOutcomes.Succeeded,
                    BeforeSnapshot: null,
                    after,
                    LeaveAuditCodes.SnapshotSchemaVersion,
                    now),
                cancellationToken);
            await database.SaveChangesAsync(cancellationToken);
        }
        finally
        {
            after.Dispose();
        }

        return new LeaveCreateResult.Success(LeaveMapping.MapDetail(request, caller));
    }

    public async Task<LeaveDecisionResult> DecideAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid leaveRequestId,
        LeaveDecisionDocument document,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);

        var request = await LoadTrackedAsync(leaveRequestId, cancellationToken);
        if (request is null)
        {
            return new LeaveDecisionResult.NotFound();
        }

        var currentStep = request.CurrentStep;
        if (currentStep is null ||
            caller.EmployeeId == request.EmployeeId ||
            !LeaveAuthorization.CanDecideStage(caller, request.DepartmentId, currentStep.Stage))
        {
            await AppendDeniedAsync(caller.EmployeeId, LeaveAuditCodes.LeaveDecideDenied, leaveRequestId, cancellationToken);
            await database.SaveChangesAsync(cancellationToken);
            return new LeaveDecisionResult.Denied();
        }

        if (request.RowVersion != document.RowVersion)
        {
            return new LeaveDecisionResult.ConcurrencyConflict();
        }

        var now = timeProvider.GetUtcNow();
        var beforeSnapshot = LeaveAuditSnapshots.BuildSafeLeaveSnapshot(request);
        if (!request.TryDecide(caller.EmployeeId, document.Decision, document.Comment, now, out var error))
        {
            beforeSnapshot.Dispose();
            return new LeaveDecisionResult.ValidationFailed(error);
        }

        var afterSnapshot = LeaveAuditSnapshots.BuildSafeLeaveSnapshot(request);
        try
        {
            await auditWriter.AppendAsync(
                new SharedAuditEventAppendRequest(
                    Guid.NewGuid(),
                    caller.EmployeeId,
                    LeaveAuditCodes.ModuleCode,
                    LeaveAuditCodes.LeaveDecided,
                    LeaveAuditCodes.ResourceType,
                    leaveRequestId,
                    SharedAuditOutcomes.Succeeded,
                    beforeSnapshot,
                    afterSnapshot,
                    LeaveAuditCodes.SnapshotSchemaVersion,
                    now),
                cancellationToken);
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new LeaveDecisionResult.ConcurrencyConflict();
        }
        finally
        {
            beforeSnapshot.Dispose();
            afterSnapshot.Dispose();
        }

        return new LeaveDecisionResult.Success(LeaveMapping.MapDetail(request, caller));
    }

    public async Task<LeaveResubmitResult> ResubmitAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid leaveRequestId,
        LeaveResubmitDocument document,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);

        var request = await LoadTrackedAsync(leaveRequestId, cancellationToken);
        if (request is null)
        {
            return new LeaveResubmitResult.NotFound();
        }

        if (caller.EmployeeId != request.EmployeeId)
        {
            return new LeaveResubmitResult.Denied();
        }

        if (request.RowVersion != document.RowVersion)
        {
            return new LeaveResubmitResult.ConcurrencyConflict();
        }

        var now = timeProvider.GetUtcNow();
        var beforeSnapshot = LeaveAuditSnapshots.BuildSafeLeaveSnapshot(request);
        if (!request.TryResubmit(document.LeaveType, document.StartDate, document.EndDate, document.Reason, now, out var error))
        {
            beforeSnapshot.Dispose();
            return new LeaveResubmitResult.ValidationFailed(error);
        }

        var afterSnapshot = LeaveAuditSnapshots.BuildSafeLeaveSnapshot(request);
        try
        {
            await auditWriter.AppendAsync(
                new SharedAuditEventAppendRequest(
                    Guid.NewGuid(),
                    caller.EmployeeId,
                    LeaveAuditCodes.ModuleCode,
                    LeaveAuditCodes.LeaveResubmitted,
                    LeaveAuditCodes.ResourceType,
                    leaveRequestId,
                    SharedAuditOutcomes.Succeeded,
                    beforeSnapshot,
                    afterSnapshot,
                    LeaveAuditCodes.SnapshotSchemaVersion,
                    now),
                cancellationToken);
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new LeaveResubmitResult.ConcurrencyConflict();
        }
        finally
        {
            beforeSnapshot.Dispose();
            afterSnapshot.Dispose();
        }

        return new LeaveResubmitResult.Success(LeaveMapping.MapDetail(request, caller));
    }

    public async Task<LeaveCancelResult> CancelAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid leaveRequestId,
        LeaveCancelDocument document,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);

        var request = await LoadTrackedAsync(leaveRequestId, cancellationToken);
        if (request is null)
        {
            return new LeaveCancelResult.NotFound();
        }

        if (!LeaveAuthorization.CanCancel(caller, request.EmployeeId))
        {
            return new LeaveCancelResult.Denied();
        }

        if (request.RowVersion != document.RowVersion)
        {
            return new LeaveCancelResult.ConcurrencyConflict();
        }

        var now = timeProvider.GetUtcNow();
        var beforeSnapshot = LeaveAuditSnapshots.BuildSafeLeaveSnapshot(request);
        if (!request.TryCancel(caller.EmployeeId, now))
        {
            beforeSnapshot.Dispose();
            return new LeaveCancelResult.ValidationFailed("This leave request can no longer be cancelled.");
        }

        var afterSnapshot = LeaveAuditSnapshots.BuildSafeLeaveSnapshot(request);
        try
        {
            await auditWriter.AppendAsync(
                new SharedAuditEventAppendRequest(
                    Guid.NewGuid(),
                    caller.EmployeeId,
                    LeaveAuditCodes.ModuleCode,
                    LeaveAuditCodes.LeaveCancelled,
                    LeaveAuditCodes.ResourceType,
                    leaveRequestId,
                    SharedAuditOutcomes.Succeeded,
                    beforeSnapshot,
                    afterSnapshot,
                    LeaveAuditCodes.SnapshotSchemaVersion,
                    now),
                cancellationToken);
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new LeaveCancelResult.ConcurrencyConflict();
        }
        finally
        {
            beforeSnapshot.Dispose();
            afterSnapshot.Dispose();
        }

        return new LeaveCancelResult.Success(LeaveMapping.MapDetail(request, caller));
    }

    private async Task AppendDeniedAsync(Guid actorEmployeeId, string actionCode, Guid? resourceId, CancellationToken cancellationToken)
    {
        await auditWriter.AppendAsync(
            new SharedAuditEventAppendRequest(
                Guid.NewGuid(),
                actorEmployeeId,
                LeaveAuditCodes.ModuleCode,
                actionCode,
                LeaveAuditCodes.ResourceType,
                resourceId,
                SharedAuditOutcomes.Denied,
                BeforeSnapshot: null,
                AfterSnapshot: null,
                SnapshotSchemaVersion: null,
                timeProvider.GetUtcNow()),
            cancellationToken);
    }

    private Task<LeaveRequest?> LoadTrackedAsync(Guid leaveRequestId, CancellationToken cancellationToken) =>
        database.LeaveRequests
            .Include(request => request.ApprovalSteps)
            .SingleOrDefaultAsync(request => request.Id == leaveRequestId, cancellationToken);
}
