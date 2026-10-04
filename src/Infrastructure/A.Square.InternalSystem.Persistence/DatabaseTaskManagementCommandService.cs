using System.Text.Json;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.SharedAudit.Domain;
using A.Square.InternalSystem.TaskManagement.Application;
using A.Square.InternalSystem.TaskManagement.Domain;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace A.Square.InternalSystem.Persistence;

public sealed class DatabaseTaskManagementCommandService(
    InternalSystemDbContext database,
    ISharedAuditEventWriter auditWriter,
    TimeProvider timeProvider) : ITaskManagementCommandService
{
    private const string OperationHistoryUniqueConstraint = "ux_task_assignment_status_history_operation";

    public async Task<TaskPreAuthResult> EvaluateCreateAccessAsync(
        CurrentEmployeeAuthorizationContext caller,
        CancellationToken cancellationToken = default)
    {
        if (TaskManagementAuthorization.CanCreateAsManager(caller))
        {
            return new TaskPreAuthResult.Authorized(null);
        }

        await AppendDeniedAsync(
            caller.EmployeeId,
            TaskManagementAuditCodes.TaskCreateDenied,
            TaskManagementAuditCodes.ResourceTypeTask,
            resourceId: null,
            cancellationToken);
        await database.SaveChangesAsync(cancellationToken);
        return new TaskPreAuthResult.Denied();
    }

    public async Task<TaskPreAuthResult> EvaluateMutationAccessAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid taskId,
        TaskMutationKind kind,
        Guid? assignmentId,
        CancellationToken cancellationToken = default)
    {
        var task = await DatabaseTaskManagementQueryService.LoadTaskAsync(
            database,
            taskId,
            asTracking: false,
            cancellationToken);
        if (task is null)
        {
            return new TaskPreAuthResult.NotFound();
        }

        if (kind == TaskMutationKind.Cancel)
        {
            if (TaskManagementAuthorization.CanCancelTask(caller, task.CreatedByEmployeeId))
            {
                return new TaskPreAuthResult.Authorized(task);
            }

            if (!DatabaseTaskManagementQueryService.IsVisible(caller, task))
            {
                return new TaskPreAuthResult.NotFound();
            }

            await AppendDeniedAsync(
                caller.EmployeeId,
                TaskManagementAuditCodes.TaskCancelDenied,
                TaskManagementAuditCodes.ResourceTypeTask,
                task.Id,
                cancellationToken);
            await database.SaveChangesAsync(cancellationToken);
            return new TaskPreAuthResult.Denied();
        }

        if (!DatabaseTaskManagementQueryService.IsVisible(caller, task))
        {
            return new TaskPreAuthResult.NotFound();
        }

        if (kind is TaskMutationKind.Accept or TaskMutationKind.Reject or TaskMutationKind.Start
            or TaskMutationKind.Complete)
        {
            if (assignmentId is not Guid transitionAssignmentId ||
                task.Assignments.All(assignment => assignment.Id != transitionAssignmentId))
            {
                return new TaskPreAuthResult.NotFound();
            }

            var transitionAssignment = task.Assignments.Single(assignment => assignment.Id == transitionAssignmentId);
            if (TaskManagementAuthorization.CanTransitionOwnAssignment(
                    caller,
                    transitionAssignment.AssigneeEmployeeId))
            {
                return new TaskPreAuthResult.Authorized(task);
            }

            await AppendDeniedAsync(
                caller.EmployeeId,
                TaskManagementAuditCodes.TaskAssignmentTransitionDenied,
                TaskManagementAuditCodes.ResourceTypeAssignment,
                transitionAssignment.Id,
                cancellationToken);
            await database.SaveChangesAsync(cancellationToken);
            return new TaskPreAuthResult.Denied();
        }

        if (kind is TaskMutationKind.Withdraw or TaskMutationKind.Replace)
        {
            if (!TaskManagementAuthorization.CanManageTask(
                    caller,
                    task.Assignments.Select(assignment => assignment.AssigneeDepartmentIdSnapshot).ToArray()))
            {
                await AppendDeniedAsync(
                    caller.EmployeeId,
                    TaskManagementAuditCodes.TaskManageDenied,
                    TaskManagementAuditCodes.ResourceTypeTask,
                    task.Id,
                    cancellationToken);
                await database.SaveChangesAsync(cancellationToken);
                return new TaskPreAuthResult.Denied();
            }

            if (assignmentId is not Guid manageAssignmentId ||
                task.Assignments.All(assignment => assignment.Id != manageAssignmentId))
            {
                return new TaskPreAuthResult.NotFound();
            }

            return new TaskPreAuthResult.Authorized(task);
        }

        var authorized = kind switch
        {
            TaskMutationKind.Update or TaskMutationKind.Archive or TaskMutationKind.Restore =>
                TaskManagementAuthorization.CanManageTask(
                    caller,
                    task.Assignments.Select(assignment => assignment.AssigneeDepartmentIdSnapshot).ToArray()),
            _ => false,
        };

        if (authorized)
        {
            return new TaskPreAuthResult.Authorized(task);
        }

        await AppendDeniedAsync(
            caller.EmployeeId,
            TaskManagementAuditCodes.TaskManageDenied,
            TaskManagementAuditCodes.ResourceTypeTask,
            task.Id,
            cancellationToken);
        await database.SaveChangesAsync(cancellationToken);
        return new TaskPreAuthResult.Denied();
    }

    public async Task<TaskCreateResult> CreateAsync(
        CurrentEmployeeAuthorizationContext caller,
        TaskCreateDocument document,
        Guid correlationId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);

        if (!TaskManagementAuthorization.CanCreateAsManager(caller))
        {
            await AppendDeniedAsync(
                caller.EmployeeId,
                TaskManagementAuditCodes.TaskCreateDenied,
                TaskManagementAuditCodes.ResourceTypeTask,
                resourceId: null,
                cancellationToken);
            await database.SaveChangesAsync(cancellationToken);
            return new TaskCreateResult.Denied();
        }

        if (!TryNormalizeCreate(document, out var title, out var description, out var priority,
                out var deadlineAt, out var timeZoneId, out var assigneeIds, out var error))
        {
            return new TaskCreateResult.ValidationFailed(error);
        }

        var departments = await LoadActiveEmployeeDepartmentsAsync(assigneeIds, cancellationToken);
        if (departments.Count != assigneeIds.Length)
        {
            return new TaskCreateResult.ValidationFailed("Every assignee must be an active employee.");
        }

        if (!TaskManagementAuthorization.CanAssignAnyActiveEmployee(caller))
        {
            var headScope = TaskManagementAuthorization.GetActiveHeadDepartmentIds(caller);
            if (assigneeIds.Any(id =>
                    departments[id] is null || !headScope.Contains(departments[id]!.Value)))
            {
                await AppendDeniedAsync(
                    caller.EmployeeId,
                    TaskManagementAuditCodes.TaskCreateDenied,
                    TaskManagementAuditCodes.ResourceTypeTask,
                    resourceId: null,
                    cancellationToken);
                await database.SaveChangesAsync(cancellationToken);
                return new TaskCreateResult.Denied();
            }
        }

        var now = timeProvider.GetUtcNow();
        var taskId = Guid.NewGuid();
        var task = new TaskItem(
            taskId,
            title,
            description,
            priority,
            deadlineAt,
            timeZoneId,
            caller.EmployeeId,
            now,
            Guid.NewGuid());

        if (document.ProjectId is not null)
        {
            task.ProjectId = document.ProjectId;
            task.ColumnId = document.ColumnId;
            task.Position = document.Position ?? 0;
        }

        foreach (var assigneeId in assigneeIds)
        {
            var assignment = new TaskAssignment(
                Guid.NewGuid(),
                taskId,
                assigneeId,
                departments[assigneeId],
                caller.EmployeeId,
                now,
                Guid.NewGuid());
            task.Assignments.Add(assignment);
            database.TaskAssignments.Add(assignment);
        }

        database.TaskItems.Add(task);

        var after = TaskManagementAuditSnapshots.BuildSafeTaskSnapshot(task, now);
        try
        {
            await auditWriter.AppendAsync(
                new SharedAuditEventAppendRequest(
                    correlationId,
                    caller.EmployeeId,
                    TaskManagementAuditCodes.ModuleCode,
                    TaskManagementAuditCodes.TaskCreated,
                    TaskManagementAuditCodes.ResourceTypeTask,
                    taskId,
                    SharedAuditOutcomes.Succeeded,
                    BeforeSnapshot: null,
                    after,
                    TaskManagementAuditCodes.SnapshotSchemaVersion,
                    now),
                cancellationToken);
            await database.SaveChangesAsync(cancellationToken);
        }
        finally
        {
            after.Dispose();
        }

        var loaded = await DatabaseTaskManagementQueryService.LoadTaskAsync(
            database,
            taskId,
            asTracking: false,
            cancellationToken);
        return loaded is null
            ? new TaskCreateResult.ValidationFailed("Created task could not be loaded.")
            : new TaskCreateResult.Success(TaskManagementMapping.ToDetail(loaded, now));
    }

    public async Task<TaskMutationResult> UpdateAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid taskId,
        TaskUpdateDocument document,
        Guid correlationId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        var task = await LoadTrackedAsync(taskId, cancellationToken);
        if (task is null || !DatabaseTaskManagementQueryService.IsVisible(caller, task))
        {
            return new TaskMutationResult.NotFound();
        }

        if (!TaskManagementAuthorization.CanManageTask(
                caller,
                task.Assignments.Select(a => a.AssigneeDepartmentIdSnapshot).ToArray()))
        {
            await AppendDeniedAsync(
                caller.EmployeeId,
                TaskManagementAuditCodes.TaskManageDenied,
                TaskManagementAuditCodes.ResourceTypeTask,
                task.Id,
                cancellationToken);
            await database.SaveChangesAsync(cancellationToken);
            return new TaskMutationResult.Denied();
        }

        if (task.IsArchived)
        {
            return new TaskMutationResult.ValidationFailed(
                "An archived task must be restored before it can be updated.");
        }

        if (task.RowVersion != document.RowVersion)
        {
            return new TaskMutationResult.ConcurrencyConflict();
        }

        if (!TryNormalizeUpdate(document, out var title, out var description, out var priority,
                out var deadlineAt, out var timeZoneId, out var error))
        {
            return new TaskMutationResult.ValidationFailed(error);
        }

        var now = timeProvider.GetUtcNow();
        var before = TaskManagementAuditSnapshots.BuildSafeTaskSnapshot(task, now);
        var changed = new List<string>();
        if (!string.Equals(task.Title, title, StringComparison.Ordinal))
        {
            changed.Add("title");
        }

        if (!string.Equals(task.Description, description, StringComparison.Ordinal))
        {
            changed.Add("description");
        }

        if (!string.Equals(task.Priority, priority, StringComparison.Ordinal))
        {
            changed.Add("priority");
        }

        if (task.DeadlineAt != deadlineAt)
        {
            changed.Add("deadline_at");
        }

        if (!string.Equals(task.TimeZoneId, timeZoneId, StringComparison.Ordinal))
        {
            changed.Add("time_zone_id");
        }

        try
        {
            task.ApplyUpdate(title, description, priority, deadlineAt, timeZoneId, now);
        }
        catch (TaskDomainException ex)
        {
            before.Dispose();
            return new TaskMutationResult.DomainConflict(ex.Message);
        }

        var after = TaskManagementAuditSnapshots.BuildSafeTaskSnapshot(task, now, changed);
        try
        {
            await auditWriter.AppendAsync(
                new SharedAuditEventAppendRequest(
                    correlationId,
                    caller.EmployeeId,
                    TaskManagementAuditCodes.ModuleCode,
                    TaskManagementAuditCodes.TaskUpdated,
                    TaskManagementAuditCodes.ResourceTypeTask,
                    task.Id,
                    SharedAuditOutcomes.Succeeded,
                    before,
                    after,
                    TaskManagementAuditCodes.SnapshotSchemaVersion,
                    now),
                cancellationToken);
            await SaveWithConcurrencyAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new TaskMutationResult.ConcurrencyConflict();
        }
        finally
        {
            before.Dispose();
            after.Dispose();
        }

        return await ReloadSuccessAsync(task.Id, cancellationToken);
    }

    public Task<TaskMutationResult> CancelAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid taskId,
        Guid rowVersion,
        Guid correlationId,
        CancellationToken cancellationToken = default) =>
        MutateTaskAsync(
            caller,
            taskId,
            rowVersion,
            correlationId,
            requireVisible: false,
            canAct: (c, t) => TaskManagementAuthorization.CanCancelTask(c, t.CreatedByEmployeeId),
            denialAction: TaskManagementAuditCodes.TaskCancelDenied,
            isNoOp: null,
            apply: (task, now) =>
            {
                if (task.IsCancelled)
                {
                    return (null, null);
                }

                task.Cancel(caller.EmployeeId, now);
                return (TaskManagementAuditCodes.TaskCancelled, null);
            },
            cancellationToken);

    public Task<TaskMutationResult> ArchiveAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid taskId,
        Guid rowVersion,
        Guid correlationId,
        CancellationToken cancellationToken = default) =>
        MutateTaskAsync(
            caller,
            taskId,
            rowVersion,
            correlationId,
            requireVisible: true,
            canAct: (c, t) => TaskManagementAuthorization.CanManageTask(
                c,
                t.Assignments.Select(a => a.AssigneeDepartmentIdSnapshot).ToArray()),
            denialAction: TaskManagementAuditCodes.TaskManageDenied,
            isNoOp: task => task.IsArchived,
            apply: (task, now) =>
            {
                if (!task.TryArchive(caller.EmployeeId, now, out var error))
                {
                    throw new TaskDomainException(error ?? "Archive failed.");
                }

                return (TaskManagementAuditCodes.TaskArchived, null);
            },
            cancellationToken);

    public Task<TaskMutationResult> RestoreAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid taskId,
        Guid rowVersion,
        Guid correlationId,
        CancellationToken cancellationToken = default) =>
        MutateTaskAsync(
            caller,
            taskId,
            rowVersion,
            correlationId,
            requireVisible: true,
            canAct: (c, t) => TaskManagementAuthorization.CanManageTask(
                c,
                t.Assignments.Select(a => a.AssigneeDepartmentIdSnapshot).ToArray()),
            denialAction: TaskManagementAuditCodes.TaskManageDenied,
            isNoOp: task => !task.IsArchived,
            apply: (task, now) =>
            {
                task.Restore(now);
                return (TaskManagementAuditCodes.TaskRestored, null);
            },
            cancellationToken);

    public Task<TaskMutationResult> AcceptAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid taskId,
        Guid assignmentId,
        Guid rowVersion,
        Guid operationId,
        Guid correlationId,
        CancellationToken cancellationToken = default) =>
        TransitionOwnAsync(
            caller,
            taskId,
            assignmentId,
            rowVersion,
            operationId,
            correlationId,
            TaskAssignmentStatuses.Accepted,
            reason: null,
            (assignment, now, _) => assignment.Accept(now),
            TaskManagementAuditCodes.TaskAssignmentAccepted,
            cancellationToken);

    public Task<TaskMutationResult> RejectAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid taskId,
        Guid assignmentId,
        Guid rowVersion,
        string reason,
        Guid operationId,
        Guid correlationId,
        CancellationToken cancellationToken = default)
    {
        if (!TaskManagementFieldNormalization.TryNormalizeRejectionReason(reason, out var normalized, out var error))
        {
            return Task.FromResult<TaskMutationResult>(new TaskMutationResult.ValidationFailed(error));
        }

        return TransitionOwnAsync(
            caller,
            taskId,
            assignmentId,
            rowVersion,
            operationId,
            correlationId,
            TaskAssignmentStatuses.Rejected,
            normalized,
            (assignment, now, r) => assignment.Reject(r!, now),
            TaskManagementAuditCodes.TaskAssignmentRejected,
            cancellationToken);
    }

    public Task<TaskMutationResult> StartAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid taskId,
        Guid assignmentId,
        Guid rowVersion,
        Guid operationId,
        Guid correlationId,
        CancellationToken cancellationToken = default) =>
        TransitionOwnAsync(
            caller,
            taskId,
            assignmentId,
            rowVersion,
            operationId,
            correlationId,
            TaskAssignmentStatuses.InProgress,
            reason: null,
            (assignment, now, _) => assignment.Start(now),
            TaskManagementAuditCodes.TaskAssignmentStarted,
            cancellationToken);

    public Task<TaskMutationResult> CompleteAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid taskId,
        Guid assignmentId,
        Guid rowVersion,
        Guid operationId,
        Guid correlationId,
        CancellationToken cancellationToken = default) =>
        TransitionOwnAsync(
            caller,
            taskId,
            assignmentId,
            rowVersion,
            operationId,
            correlationId,
            TaskAssignmentStatuses.Completed,
            reason: null,
            (assignment, now, _) => assignment.Complete(now),
            TaskManagementAuditCodes.TaskAssignmentCompleted,
            cancellationToken);

    public async Task<TaskMutationResult> WithdrawAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid taskId,
        Guid assignmentId,
        Guid rowVersion,
        Guid operationId,
        Guid correlationId,
        CancellationToken cancellationToken = default)
    {
        if (operationId == Guid.Empty)
        {
            return new TaskMutationResult.ValidationFailed("A non-empty assignment operation id is required.");
        }

        var task = await LoadTrackedAsync(taskId, cancellationToken);
        if (task is null || !DatabaseTaskManagementQueryService.IsVisible(caller, task))
        {
            return new TaskMutationResult.NotFound();
        }

        if (!TaskManagementAuthorization.CanManageTask(
                caller,
                task.Assignments.Select(a => a.AssigneeDepartmentIdSnapshot).ToArray()))
        {
            await AppendDeniedAsync(
                caller.EmployeeId,
                TaskManagementAuditCodes.TaskManageDenied,
                TaskManagementAuditCodes.ResourceTypeTask,
                task.Id,
                cancellationToken);
            await database.SaveChangesAsync(cancellationToken);
            return new TaskMutationResult.Denied();
        }

        if (task.IsArchived || task.IsCancelled)
        {
            return new TaskMutationResult.ValidationFailed("A cancelled or archived task cannot be modified.");
        }

        var assignment = task.Assignments.SingleOrDefault(a => a.Id == assignmentId);
        if (assignment is null)
        {
            return new TaskMutationResult.NotFound();
        }

        var existing = await FindHistoryAsync(assignmentId, operationId, cancellationToken);
        if (existing is not null)
        {
            if (string.Equals(existing.NewStatus, TaskAssignmentStatuses.Withdrawn, StringComparison.Ordinal))
            {
                return await ReloadNoOpAsync(task.Id, cancellationToken);
            }

            return new TaskMutationResult.ConcurrencyConflict();
        }

        if (assignment.RowVersion != rowVersion)
        {
            return new TaskMutationResult.ConcurrencyConflict();
        }

        if (TaskDerivedStatus.CountUnresolvedAssignments(task) == 1 &&
            TaskAssignmentStatuses.IsUnresolved(assignment.Status))
        {
            return new TaskMutationResult.DomainConflict(
                "Withdrawing the final unresolved assignment is forbidden.");
        }

        var now = timeProvider.GetUtcNow();
        var versionBefore = assignment.RowVersion;
        var previousStatus = assignment.Status;
        var before = TaskManagementAuditSnapshots.BuildSafeAssignmentSnapshot(assignment, task.Id);
        try
        {
            assignment.Withdraw(caller.EmployeeId, now);
        }
        catch (TaskDomainException ex)
        {
            before.Dispose();
            return new TaskMutationResult.DomainConflict(ex.Message);
        }

        return await PersistAssignmentTransitionAsync(
            caller,
            task,
            assignment,
            previousStatus,
            TaskAssignmentStatuses.Withdrawn,
            reason: null,
            operationId,
            versionBefore,
            correlationId,
            TaskManagementAuditCodes.TaskAssignmentWithdrawn,
            before,
            now,
            cancellationToken);
    }

    public async Task<TaskMutationResult> ReplaceAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid taskId,
        Guid assignmentId,
        Guid rowVersion,
        Guid newAssigneeEmployeeId,
        Guid operationId,
        Guid correlationId,
        CancellationToken cancellationToken = default)
    {
        if (operationId == Guid.Empty)
        {
            return new TaskMutationResult.ValidationFailed("A non-empty assignment operation id is required.");
        }

        if (newAssigneeEmployeeId == Guid.Empty)
        {
            return new TaskMutationResult.ValidationFailed("newAssigneeEmployeeId is required.");
        }

        var task = await LoadTrackedAsync(taskId, cancellationToken);
        if (task is null || !DatabaseTaskManagementQueryService.IsVisible(caller, task))
        {
            return new TaskMutationResult.NotFound();
        }

        if (!TaskManagementAuthorization.CanManageTask(
                caller,
                task.Assignments.Select(a => a.AssigneeDepartmentIdSnapshot).ToArray()))
        {
            await AppendDeniedAsync(
                caller.EmployeeId,
                TaskManagementAuditCodes.TaskManageDenied,
                TaskManagementAuditCodes.ResourceTypeTask,
                task.Id,
                cancellationToken);
            await database.SaveChangesAsync(cancellationToken);
            return new TaskMutationResult.Denied();
        }

        if (task.IsArchived || task.IsCancelled)
        {
            return new TaskMutationResult.ValidationFailed("A cancelled or archived task cannot be modified.");
        }

        var assignment = task.Assignments.SingleOrDefault(a => a.Id == assignmentId);
        if (assignment is null)
        {
            return new TaskMutationResult.NotFound();
        }

        var existing = await FindHistoryAsync(assignmentId, operationId, cancellationToken);
        if (existing is not null)
        {
            if (string.Equals(existing.NewStatus, TaskAssignmentStatuses.Replaced, StringComparison.Ordinal))
            {
                return await ReloadNoOpAsync(task.Id, cancellationToken);
            }

            return new TaskMutationResult.ConcurrencyConflict();
        }

        if (assignment.RowVersion != rowVersion)
        {
            return new TaskMutationResult.ConcurrencyConflict();
        }

        if (assignment.AssigneeEmployeeId == newAssigneeEmployeeId)
        {
            return new TaskMutationResult.ValidationFailed("The replacement assignee must be different.");
        }

        var departments = await LoadActiveEmployeeDepartmentsAsync([newAssigneeEmployeeId], cancellationToken);
        if (!departments.TryGetValue(newAssigneeEmployeeId, out var departmentId))
        {
            return new TaskMutationResult.ValidationFailed("Every assignee must be an active employee.");
        }

        if (!TaskManagementAuthorization.CanAssignAnyActiveEmployee(caller))
        {
            var headScope = TaskManagementAuthorization.GetActiveHeadDepartmentIds(caller);
            if (departmentId is null || !headScope.Contains(departmentId.Value))
            {
                await AppendDeniedAsync(
                    caller.EmployeeId,
                    TaskManagementAuditCodes.TaskManageDenied,
                    TaskManagementAuditCodes.ResourceTypeTask,
                    task.Id,
                    cancellationToken);
                await database.SaveChangesAsync(cancellationToken);
                return new TaskMutationResult.Denied();
            }
        }

        if (task.Assignments.Any(existingAssignment =>
                TaskAssignmentStatuses.IsUnresolved(existingAssignment.Status) &&
                existingAssignment.AssigneeEmployeeId == newAssigneeEmployeeId))
        {
            return new TaskMutationResult.ValidationFailed(
                "The employee already has an unresolved assignment for this task.");
        }

        var now = timeProvider.GetUtcNow();
        var replacement = new TaskAssignment(
            Guid.NewGuid(),
            task.Id,
            newAssigneeEmployeeId,
            departmentId,
            caller.EmployeeId,
            now,
            Guid.NewGuid());

        var versionBefore = assignment.RowVersion;
        var previousStatus = assignment.Status;
        var before = TaskManagementAuditSnapshots.BuildSafeAssignmentSnapshot(assignment, task.Id);
        try
        {
            assignment.ReplaceWith(replacement.Id);
        }
        catch (TaskDomainException ex)
        {
            before.Dispose();
            return new TaskMutationResult.DomainConflict(ex.Message);
        }

        task.Assignments.Add(replacement);
        database.TaskAssignments.Add(replacement);

        var history = new TaskAssignmentStatusHistory(
            Guid.NewGuid(),
            assignment.Id,
            previousStatus,
            TaskAssignmentStatuses.Replaced,
            caller.EmployeeId,
            reason: null,
            operationId,
            versionBefore,
            Guid.NewGuid(),
            now);
        database.TaskAssignmentStatusHistories.Add(history);

        var after = TaskManagementAuditSnapshots.BuildSafeAssignmentSnapshot(assignment, task.Id);
        try
        {
            await auditWriter.AppendAsync(
                new SharedAuditEventAppendRequest(
                    correlationId,
                    caller.EmployeeId,
                    TaskManagementAuditCodes.ModuleCode,
                    TaskManagementAuditCodes.TaskAssignmentReplaced,
                    TaskManagementAuditCodes.ResourceTypeAssignment,
                    assignment.Id,
                    SharedAuditOutcomes.Succeeded,
                    before,
                    after,
                    TaskManagementAuditCodes.SnapshotSchemaVersion,
                    now),
                cancellationToken);
            await SaveWithConcurrencyAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            ClearFailedTrackedChanges();
            return new TaskMutationResult.ConcurrencyConflict();
        }
        catch (DbUpdateException exception) when (IsOperationHistoryUniqueViolation(exception))
        {
            ClearFailedTrackedChanges();
            return await ResolveOperationIdConflictAsync(
                task.Id,
                assignmentId,
                operationId,
                TaskAssignmentStatuses.Replaced,
                cancellationToken);
        }
        finally
        {
            before.Dispose();
            after.Dispose();
        }

        return await ReloadSuccessAsync(task.Id, cancellationToken);
    }

    private async Task<TaskMutationResult> MutateTaskAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid taskId,
        Guid rowVersion,
        Guid correlationId,
        bool requireVisible,
        Func<CurrentEmployeeAuthorizationContext, TaskItem, bool> canAct,
        string denialAction,
        Func<TaskItem, bool>? isNoOp,
        Func<TaskItem, DateTimeOffset, (string? Action, IReadOnlyList<string>? ChangedFields)> apply,
        CancellationToken cancellationToken)
    {
        var task = await LoadTrackedAsync(taskId, cancellationToken);
        if (task is null)
        {
            return new TaskMutationResult.NotFound();
        }

        var visible = DatabaseTaskManagementQueryService.IsVisible(caller, task);
        if (requireVisible && !visible)
        {
            return new TaskMutationResult.NotFound();
        }

        if (!canAct(caller, task))
        {
            if (!visible)
            {
                return new TaskMutationResult.NotFound();
            }

            await AppendDeniedAsync(
                caller.EmployeeId,
                denialAction,
                TaskManagementAuditCodes.ResourceTypeTask,
                task.Id,
                cancellationToken);
            await database.SaveChangesAsync(cancellationToken);
            return new TaskMutationResult.Denied();
        }

        if (isNoOp is not null && isNoOp(task))
        {
            return await ReloadNoOpAsync(task.Id, cancellationToken);
        }

        if (task.RowVersion != rowVersion)
        {
            return new TaskMutationResult.ConcurrencyConflict();
        }

        var now = timeProvider.GetUtcNow();
        var before = TaskManagementAuditSnapshots.BuildSafeTaskSnapshot(task, now);
        string? action;
        IReadOnlyList<string>? changed;
        try
        {
            (action, changed) = apply(task, now);
        }
        catch (TaskDomainException ex)
        {
            before.Dispose();
            return new TaskMutationResult.DomainConflict(ex.Message);
        }

        if (action is null)
        {
            before.Dispose();
            return await ReloadNoOpAsync(task.Id, cancellationToken);
        }

        var after = TaskManagementAuditSnapshots.BuildSafeTaskSnapshot(task, now, changed);
        try
        {
            await auditWriter.AppendAsync(
                new SharedAuditEventAppendRequest(
                    correlationId,
                    caller.EmployeeId,
                    TaskManagementAuditCodes.ModuleCode,
                    action,
                    TaskManagementAuditCodes.ResourceTypeTask,
                    task.Id,
                    SharedAuditOutcomes.Succeeded,
                    before,
                    after,
                    TaskManagementAuditCodes.SnapshotSchemaVersion,
                    now),
                cancellationToken);
            await SaveWithConcurrencyAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new TaskMutationResult.ConcurrencyConflict();
        }
        finally
        {
            before.Dispose();
            after.Dispose();
        }

        return await ReloadSuccessAsync(task.Id, cancellationToken);
    }

    private async Task<TaskMutationResult> TransitionOwnAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid taskId,
        Guid assignmentId,
        Guid rowVersion,
        Guid operationId,
        Guid correlationId,
        string newStatus,
        string? reason,
        Action<TaskAssignment, DateTimeOffset, string?> apply,
        string auditAction,
        CancellationToken cancellationToken)
    {
        if (operationId == Guid.Empty)
        {
            return new TaskMutationResult.ValidationFailed("A non-empty assignment operation id is required.");
        }

        var task = await LoadTrackedAsync(taskId, cancellationToken);
        if (task is null || !DatabaseTaskManagementQueryService.IsVisible(caller, task))
        {
            return new TaskMutationResult.NotFound();
        }

        var assignment = task.Assignments.SingleOrDefault(a => a.Id == assignmentId);
        if (assignment is null)
        {
            return new TaskMutationResult.NotFound();
        }

        if (!TaskManagementAuthorization.CanTransitionOwnAssignment(caller, assignment.AssigneeEmployeeId))
        {
            await AppendDeniedAsync(
                caller.EmployeeId,
                TaskManagementAuditCodes.TaskAssignmentTransitionDenied,
                TaskManagementAuditCodes.ResourceTypeAssignment,
                assignment.Id,
                cancellationToken);
            await database.SaveChangesAsync(cancellationToken);
            return new TaskMutationResult.Denied();
        }

        if (task.IsArchived || task.IsCancelled)
        {
            return new TaskMutationResult.ValidationFailed("A cancelled or archived task cannot be modified.");
        }

        var existing = await FindHistoryAsync(assignmentId, operationId, cancellationToken);
        if (existing is not null)
        {
            if (string.Equals(existing.NewStatus, newStatus, StringComparison.Ordinal))
            {
                return await ReloadNoOpAsync(task.Id, cancellationToken);
            }

            return new TaskMutationResult.ConcurrencyConflict();
        }

        if (assignment.RowVersion != rowVersion)
        {
            return new TaskMutationResult.ConcurrencyConflict();
        }

        var now = timeProvider.GetUtcNow();
        var versionBefore = assignment.RowVersion;
        var previousStatus = assignment.Status;
        var before = TaskManagementAuditSnapshots.BuildSafeAssignmentSnapshot(assignment, task.Id);
        try
        {
            apply(assignment, now, reason);
        }
        catch (TaskDomainException ex)
        {
            before.Dispose();
            return new TaskMutationResult.DomainConflict(ex.Message);
        }

        return await PersistAssignmentTransitionAsync(
            caller,
            task,
            assignment,
            previousStatus,
            newStatus,
            reason,
            operationId,
            versionBefore,
            correlationId,
            auditAction,
            before,
            now,
            cancellationToken);
    }

    private async Task<TaskMutationResult> PersistAssignmentTransitionAsync(
        CurrentEmployeeAuthorizationContext caller,
        TaskItem task,
        TaskAssignment assignment,
        string previousStatus,
        string newStatus,
        string? reason,
        Guid operationId,
        Guid versionBefore,
        Guid correlationId,
        string auditAction,
        JsonDocument before,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var history = new TaskAssignmentStatusHistory(
            Guid.NewGuid(),
            assignment.Id,
            previousStatus,
            newStatus,
            caller.EmployeeId,
            reason,
            operationId,
            versionBefore,
            Guid.NewGuid(),
            now);
        database.TaskAssignmentStatusHistories.Add(history);

        var after = TaskManagementAuditSnapshots.BuildSafeAssignmentSnapshot(assignment, task.Id);
        try
        {
            await auditWriter.AppendAsync(
                new SharedAuditEventAppendRequest(
                    correlationId,
                    caller.EmployeeId,
                    TaskManagementAuditCodes.ModuleCode,
                    auditAction,
                    TaskManagementAuditCodes.ResourceTypeAssignment,
                    assignment.Id,
                    SharedAuditOutcomes.Succeeded,
                    before,
                    after,
                    TaskManagementAuditCodes.SnapshotSchemaVersion,
                    now),
                cancellationToken);
            await SaveWithConcurrencyAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            ClearFailedTrackedChanges();
            return new TaskMutationResult.ConcurrencyConflict();
        }
        catch (DbUpdateException exception) when (IsOperationHistoryUniqueViolation(exception))
        {
            ClearFailedTrackedChanges();
            return await ResolveOperationIdConflictAsync(
                task.Id,
                assignment.Id,
                operationId,
                newStatus,
                cancellationToken);
        }
        finally
        {
            before.Dispose();
            after.Dispose();
        }

        return await ReloadSuccessAsync(task.Id, cancellationToken);
    }

    private async Task<TaskMutationResult> ResolveOperationIdConflictAsync(
        Guid taskId,
        Guid assignmentId,
        Guid operationId,
        string expectedNewStatus,
        CancellationToken cancellationToken)
    {
        var existing = await FindHistoryAsync(assignmentId, operationId, cancellationToken);
        if (existing is null)
        {
            return new TaskMutationResult.ConcurrencyConflict();
        }

        if (string.Equals(existing.NewStatus, expectedNewStatus, StringComparison.Ordinal))
        {
            return await ReloadNoOpAsync(taskId, cancellationToken);
        }

        return new TaskMutationResult.ConcurrencyConflict();
    }

    private void ClearFailedTrackedChanges() => database.ChangeTracker.Clear();

    private static bool IsOperationHistoryUniqueViolation(DbUpdateException exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is PostgresException postgres &&
                postgres.SqlState == PostgresErrorCodes.UniqueViolation &&
                string.Equals(postgres.ConstraintName, OperationHistoryUniqueConstraint, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private async Task<Dictionary<Guid, Guid?>> LoadActiveEmployeeDepartmentsAsync(
        IReadOnlyCollection<Guid> employeeIds,
        CancellationToken cancellationToken)
    {
        var employees = await database.Employees
            .AsNoTracking()
            .Where(employee =>
                employeeIds.Contains(employee.Id) &&
                employee.EmploymentStatus == EmploymentStatus.Active)
            .Select(employee => employee.Id)
            .ToListAsync(cancellationToken);

        var memberships = await database.EmployeeDepartmentMemberships
            .AsNoTracking()
            .Where(membership =>
                employees.Contains(membership.EmployeeId) &&
                membership.EndedAt == null)
            .Select(membership => new { membership.EmployeeId, membership.DepartmentId })
            .ToListAsync(cancellationToken);

        var result = new Dictionary<Guid, Guid?>();
        foreach (var employeeId in employees)
        {
            result[employeeId] = memberships
                .Where(membership => membership.EmployeeId == employeeId)
                .Select(membership => (Guid?)membership.DepartmentId)
                .FirstOrDefault();
        }

        return result;
    }

    private async Task<TaskAssignmentStatusHistory?> FindHistoryAsync(
        Guid assignmentId,
        Guid operationId,
        CancellationToken cancellationToken) =>
        await database.TaskAssignmentStatusHistories
            .AsNoTracking()
            .SingleOrDefaultAsync(
                history => history.TaskAssignmentId == assignmentId && history.OperationId == operationId,
                cancellationToken);

    private async Task<TaskItem?> LoadTrackedAsync(Guid taskId, CancellationToken cancellationToken) =>
        await DatabaseTaskManagementQueryService.LoadTaskAsync(
            database,
            taskId,
            asTracking: true,
            cancellationToken);

    private async Task SaveWithConcurrencyAsync(CancellationToken cancellationToken)
    {
        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw;
        }
    }

    private async Task<TaskMutationResult> ReloadSuccessAsync(Guid taskId, CancellationToken cancellationToken)
    {
        var loaded = await DatabaseTaskManagementQueryService.LoadTaskAsync(
            database,
            taskId,
            asTracking: false,
            cancellationToken);
        return loaded is null
            ? new TaskMutationResult.NotFound()
            : new TaskMutationResult.Success(
                TaskManagementMapping.ToDetail(loaded, timeProvider.GetUtcNow()));
    }

    private async Task<TaskMutationResult> ReloadNoOpAsync(Guid taskId, CancellationToken cancellationToken)
    {
        var loaded = await DatabaseTaskManagementQueryService.LoadTaskAsync(
            database,
            taskId,
            asTracking: false,
            cancellationToken);
        return loaded is null
            ? new TaskMutationResult.NotFound()
            : new TaskMutationResult.NoOp(
                TaskManagementMapping.ToDetail(loaded, timeProvider.GetUtcNow()));
    }

    private async Task AppendDeniedAsync(
        Guid actorEmployeeId,
        string actionCode,
        string resourceType,
        Guid? resourceId,
        CancellationToken cancellationToken)
    {
        await auditWriter.AppendAsync(
            new SharedAuditEventAppendRequest(
                Guid.NewGuid(),
                actorEmployeeId,
                TaskManagementAuditCodes.ModuleCode,
                actionCode,
                resourceType,
                resourceId,
                SharedAuditOutcomes.Denied,
                BeforeSnapshot: null,
                AfterSnapshot: null,
                SnapshotSchemaVersion: null,
                timeProvider.GetUtcNow()),
            cancellationToken);
    }

    private static bool TryNormalizeCreate(
        TaskCreateDocument document,
        out string title,
        out string? description,
        out string priority,
        out DateTimeOffset deadlineAt,
        out string timeZoneId,
        out Guid[] assigneeIds,
        out string error)
    {
        title = string.Empty;
        description = null;
        priority = string.Empty;
        deadlineAt = default;
        timeZoneId = string.Empty;
        assigneeIds = [];
        error = string.Empty;

        if (!TaskManagementFieldNormalization.TryNormalizeTitle(document.Title, out title, out error) ||
            !TaskManagementFieldNormalization.TryNormalizeOptionalDescription(
                document.Description,
                out description,
                out error) ||
            !TaskManagementFieldNormalization.TryNormalizePriority(document.Priority, out priority, out error) ||
            !TaskManagementFieldNormalization.TryNormalizeIanaTimeZoneId(
                document.TimeZoneId,
                out timeZoneId,
                out error))
        {
            return false;
        }

        deadlineAt = document.DeadlineAt.ToUniversalTime();
        if (document.AssigneeEmployeeIds is null ||
            document.AssigneeEmployeeIds.Count == 0 ||
            document.AssigneeEmployeeIds.Any(id => id == Guid.Empty) ||
            document.AssigneeEmployeeIds.Distinct().Count() != document.AssigneeEmployeeIds.Count)
        {
            error = "At least one distinct active assignee is required.";
            return false;
        }

        assigneeIds = document.AssigneeEmployeeIds.ToArray();
        return true;
    }

    private static bool TryNormalizeUpdate(
        TaskUpdateDocument document,
        out string title,
        out string? description,
        out string priority,
        out DateTimeOffset deadlineAt,
        out string timeZoneId,
        out string error)
    {
        title = string.Empty;
        description = null;
        priority = string.Empty;
        deadlineAt = default;
        timeZoneId = string.Empty;
        error = string.Empty;

        if (!TaskManagementFieldNormalization.TryNormalizeTitle(document.Title, out title, out error) ||
            !TaskManagementFieldNormalization.TryNormalizeOptionalDescription(
                document.Description,
                out description,
                out error) ||
            !TaskManagementFieldNormalization.TryNormalizePriority(document.Priority, out priority, out error) ||
            !TaskManagementFieldNormalization.TryNormalizeIanaTimeZoneId(
                document.TimeZoneId,
                out timeZoneId,
                out error))
        {
            return false;
        }

        deadlineAt = document.DeadlineAt.ToUniversalTime();
        return true;
    }
}
