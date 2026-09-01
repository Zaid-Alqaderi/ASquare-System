using System.Text.Json;
using A.Square.InternalSystem.Foundation.Domain;
using A.Square.InternalSystem.Modules.Tasks.Domain;

namespace A.Square.InternalSystem.Modules.Tasks.Application;

public sealed class TaskManagementService : ITaskService
{
    private readonly ITaskRepository _repository;
    private readonly ITaskAuthorization _authorization;
    private readonly ITaskArchivedAccessPolicy _archivedAccessPolicy;
    private readonly TaskValidator _validator;
    private readonly TimeProvider _timeProvider;

    public TaskManagementService(
        ITaskRepository repository,
        ITaskAuthorization authorization,
        ITaskArchivedAccessPolicy archivedAccessPolicy,
        TaskValidator validator,
        TimeProvider timeProvider)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _authorization = authorization ?? throw new ArgumentNullException(nameof(authorization));
        _archivedAccessPolicy = archivedAccessPolicy ?? throw new ArgumentNullException(nameof(archivedAccessPolicy));
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public async Task<IReadOnlyList<TaskSnapshot>> ListAsync(
        Guid actorEmployeeId,
        bool includeArchived,
        CancellationToken cancellationToken)
    {
        var actor = await RequireActiveAsync(actorEmployeeId, cancellationToken);
        EnsureArchivedAccess(actor, includeArchived);
        var visibility = BuildVisibilityScope(actor);
        var tasks = await _repository.ListAsync(visibility, includeArchived, cancellationToken);
        return tasks.Select(Map).ToArray();
    }

    public async Task<TaskSnapshot> GetAsync(
        Guid actorEmployeeId,
        Guid taskId,
        bool includeArchived,
        CancellationToken cancellationToken)
    {
        var actor = await RequireActiveAsync(actorEmployeeId, cancellationToken);
        EnsureArchivedAccess(actor, includeArchived);
        var task = await RequireTaskAsync(taskId, includeArchived, cancellationToken);
        EnsureVisible(BuildVisibilityScope(actor), task);
        return Map(task);
    }

    public async Task<TaskSnapshot> CreateAsync(
        CreateTaskCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var actor = await RequireActiveAsync(command.ActorEmployeeId, cancellationToken);
        if (!actor.IsCeo && !actor.IsGlobalAdministrator && actor.HeadDepartmentIds.Count == 0)
        {
            throw new TaskAccessDeniedException();
        }

        var draft = _validator.Validate(
            command.Title,
            command.Description,
            command.Priority,
            command.DeadlineAt,
            command.TimeZoneId);
        var assigneeIds = ValidateAssigneeIds(command.AssigneeEmployeeIds);
        var departments = await _repository.GetActiveEmployeeDepartmentsAsync(assigneeIds, cancellationToken);
        if (departments.Count != assigneeIds.Count)
        {
            throw new TaskAccessDeniedException();
        }

        if (!actor.IsCeo && !actor.IsGlobalAdministrator
            && assigneeIds.Any(id => departments[id] is null || !actor.HeadDepartmentIds.Contains(departments[id]!.Value)))
        {
            throw new TaskAccessDeniedException();
        }

        var now = _timeProvider.GetUtcNow();
        var task = new TaskItem(
            Guid.NewGuid(),
            draft.Title,
            draft.Description,
            draft.Priority,
            draft.DeadlineAt,
            draft.TimeZoneId,
            command.ActorEmployeeId,
            now);
        var assignments = assigneeIds
            .Select(employeeId => new TaskAssignment(
                Guid.NewGuid(),
                task.Id,
                employeeId,
                departments[employeeId],
                command.ActorEmployeeId,
                now))
            .ToArray();
        foreach (var assignment in assignments)
        {
            task.Assignments.Add(assignment);
        }

        var audits = new List<AuditEvent>
        {
            CreateAudit(
                command.ActorEmployeeId,
                "TaskCreated",
                task.Id,
                null,
                new
                {
                    task.Title,
                    task.Description,
                    task.Priority,
                    task.DeadlineAt,
                    task.TimeZoneId,
                    assigneeCount = assignments.Length,
                },
                command.CorrelationId,
                now),
        };
        audits.AddRange(assignments.Select(assignment => CreateAudit(
            command.ActorEmployeeId,
            "TaskAssigned",
            assignment.Id,
            null,
            new
            {
                taskId = task.Id,
                assignment.AssigneeEmployeeId,
                assignment.AssigneeDepartmentIdSnapshot,
            },
            command.CorrelationId,
            now)));

        await _repository.CreateAsync(task, assignments, audits, cancellationToken);
        return Map(await RequireTaskAsync(task.Id, includeArchived: true, cancellationToken: cancellationToken));
    }

    public async Task<TaskSnapshot> UpdateAsync(
        UpdateTaskCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var actor = await RequireActiveAsync(command.ActorEmployeeId, cancellationToken);
        var task = await RequireTaskAsync(command.TaskId, includeArchived: true, cancellationToken: cancellationToken);
        EnsureCanManage(actor, task);
        EnsureTaskNotArchived(task);
        EnsureExpectedVersion(task.RowVersion, command.ExpectedRowVersion);
        var draft = _validator.Validate(
            command.Title,
            command.Description,
            command.Priority,
            command.DeadlineAt,
            command.TimeZoneId);
        var now = _timeProvider.GetUtcNow();
        var audit = CreateAudit(
            command.ActorEmployeeId,
            "TaskUpdated",
            task.Id,
            new { task.Title, task.Description, task.Priority, task.DeadlineAt, task.TimeZoneId },
            new { draft.Title, draft.Description, draft.Priority, draft.DeadlineAt, draft.TimeZoneId },
            command.CorrelationId,
            now);
        await _repository.UpdateAsync(
            task.Id,
            command.ExpectedRowVersion,
            draft.Title,
            draft.Description,
            draft.Priority,
            draft.DeadlineAt,
            draft.TimeZoneId,
            now,
            audit,
            cancellationToken);
        return Map(await RequireTaskAsync(task.Id, includeArchived: true, cancellationToken: cancellationToken));
    }

    public async Task<TaskSnapshot> CancelAsync(
        CancelTaskCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var actor = await RequireActiveAsync(command.ActorEmployeeId, cancellationToken);
        var task = await RequireTaskAsync(command.TaskId, includeArchived: true, cancellationToken: cancellationToken);
        if (!actor.IsCeo && task.CreatedByEmployeeId != command.ActorEmployeeId)
        {
            throw new TaskAccessDeniedException();
        }

        EnsureTaskNotArchived(task);
        EnsureExpectedVersion(task.RowVersion, command.ExpectedRowVersion);
        if (task.CancelledAt is not null)
        {
            return Map(task);
        }

        var now = _timeProvider.GetUtcNow();
        var audit = CreateAudit(
            command.ActorEmployeeId,
            "TaskCancelled",
            task.Id,
            new { task.CancelledAt, task.CancelledByEmployeeId },
            new { cancelledAt = now, cancelledByEmployeeId = command.ActorEmployeeId },
            command.CorrelationId,
            now);
        await _repository.CancelAsync(
            task.Id,
            command.ExpectedRowVersion,
            command.ActorEmployeeId,
            now,
            audit,
            cancellationToken);
        return Map(await RequireTaskAsync(task.Id, includeArchived: true, cancellationToken: cancellationToken));
    }

    public async Task<TaskSnapshot> ArchiveAsync(
        ArchiveTaskCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var actor = await RequireActiveAsync(command.ActorEmployeeId, cancellationToken);
        var task = await RequireTaskAsync(command.TaskId, includeArchived: true, cancellationToken: cancellationToken);
        EnsureCanManage(actor, task);
        EnsureExpectedVersion(task.RowVersion, command.ExpectedRowVersion);
        if (task.ArchivedAt is not null)
        {
            return Map(task);
        }

        var now = _timeProvider.GetUtcNow();
        var audit = CreateAudit(
            command.ActorEmployeeId,
            "TaskArchived",
            task.Id,
            new { task.ArchivedAt },
            new { archivedAt = now },
            command.CorrelationId,
            now);
        await _repository.ArchiveAsync(task.Id, command.ExpectedRowVersion, now, audit, cancellationToken);
        return Map(await RequireTaskAsync(task.Id, includeArchived: true, cancellationToken: cancellationToken));
    }

    public async Task<TaskSnapshot> RestoreAsync(
        RestoreTaskCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var actor = await RequireActiveAsync(command.ActorEmployeeId, cancellationToken);
        var task = await RequireTaskAsync(command.TaskId, includeArchived: true, cancellationToken: cancellationToken);
        EnsureCanManage(actor, task);
        EnsureExpectedVersion(task.RowVersion, command.ExpectedRowVersion);
        if (task.ArchivedAt is null)
        {
            return Map(task);
        }

        var now = _timeProvider.GetUtcNow();
        var audit = CreateAudit(
            command.ActorEmployeeId,
            "TaskRestored",
            task.Id,
            new { task.ArchivedAt },
            new { archivedAt = (DateTimeOffset?)null },
            command.CorrelationId,
            now);
        await _repository.RestoreAsync(task.Id, command.ExpectedRowVersion, now, audit, cancellationToken);
        return Map(await RequireTaskAsync(task.Id, includeArchived: true, cancellationToken: cancellationToken));
    }

    public Task<TaskSnapshot> AcceptAsync(
        AcceptTaskAssignmentCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        return TransitionAsync(
            command.ActorEmployeeId,
            command.TaskId,
            command.AssignmentId,
            command.ExpectedRowVersion,
            TaskAssignmentStatus.Accepted,
            null,
            command.OperationId,
            command.CorrelationId,
            cancellationToken);
    }

    public Task<TaskSnapshot> RejectAsync(
        RejectTaskAssignmentCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        return TransitionAsync(
            command.ActorEmployeeId,
            command.TaskId,
            command.AssignmentId,
            command.ExpectedRowVersion,
            TaskAssignmentStatus.Rejected,
            _validator.ValidateRejectionReason(command.Reason),
            command.OperationId,
            command.CorrelationId,
            cancellationToken);
    }

    public Task<TaskSnapshot> StartAsync(
        StartTaskAssignmentCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        return TransitionAsync(
            command.ActorEmployeeId,
            command.TaskId,
            command.AssignmentId,
            command.ExpectedRowVersion,
            TaskAssignmentStatus.InProgress,
            null,
            command.OperationId,
            command.CorrelationId,
            cancellationToken);
    }

    public Task<TaskSnapshot> CompleteAsync(
        CompleteTaskAssignmentCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        return TransitionAsync(
            command.ActorEmployeeId,
            command.TaskId,
            command.AssignmentId,
            command.ExpectedRowVersion,
            TaskAssignmentStatus.Completed,
            null,
            command.OperationId,
            command.CorrelationId,
            cancellationToken);
    }

    public async Task<TaskSnapshot> ReplaceAsync(
        ReplaceTaskAssignmentCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        EnsureOperationId(command.OperationId);
        var actor = await RequireActiveAsync(command.ActorEmployeeId, cancellationToken);
        var task = await RequireTaskAsync(command.TaskId, includeArchived: true, cancellationToken: cancellationToken);
        EnsureCanManage(actor, task);
        EnsureTaskOpen(task);
        var assignment = RequireAssignment(task, command.AssignmentId);
        if (await _repository.HasAssignmentOperationAsync(command.AssignmentId, command.OperationId, cancellationToken))
        {
            return Map(task);
        }
        EnsureExpectedVersion(assignment.RowVersion, command.ExpectedRowVersion);

        if (assignment.AssigneeEmployeeId == command.NewAssigneeEmployeeId)
        {
            throw new TaskValidationException("The replacement assignee must be different.");
        }

        if (command.NewAssigneeEmployeeId == Guid.Empty)
        {
            throw new TaskValidationException("A replacement assignee is required.");
        }

        var departments = await _repository.GetActiveEmployeeDepartmentsAsync(
            [command.NewAssigneeEmployeeId],
            cancellationToken);
        if (!departments.TryGetValue(command.NewAssigneeEmployeeId, out var departmentId))
        {
            throw new TaskAccessDeniedException();
        }

        if (!actor.IsCeo && !actor.IsGlobalAdministrator
            && (departmentId is null || !actor.HeadDepartmentIds.Contains(departmentId.Value)))
        {
            throw new TaskAccessDeniedException();
        }

        if (task.Assignments.Any(existing =>
                existing.Status is not (TaskAssignmentStatus.Withdrawn or TaskAssignmentStatus.Replaced)
                && existing.AssigneeEmployeeId == command.NewAssigneeEmployeeId))
        {
            throw new TaskValidationException("The employee already has an unresolved assignment for this task.");
        }

        var now = _timeProvider.GetUtcNow();
        var replacement = new TaskAssignment(
            Guid.NewGuid(),
            task.Id,
            command.NewAssigneeEmployeeId,
            departmentId,
            command.ActorEmployeeId,
            now);
        var history = CreateHistory(
            assignment,
            TaskAssignmentStatus.Replaced,
            null,
            command.ActorEmployeeId,
            command.OperationId,
            now);
        var audit = CreateAudit(
            command.ActorEmployeeId,
            "TaskAssignmentReassigned",
            assignment.Id,
            new { assignment.AssigneeEmployeeId, assignment.Status },
            new
            {
                replacementAssignmentId = replacement.Id,
                replacement.AssigneeEmployeeId,
                replacement.AssigneeDepartmentIdSnapshot,
                status = replacement.Status,
            },
            command.CorrelationId,
            now);
        await _repository.ReplaceAssignmentAsync(
            task.Id,
            assignment.Id,
            command.ExpectedRowVersion,
            replacement,
            history,
            audit,
            cancellationToken);
        return Map(await RequireTaskAsync(task.Id, includeArchived: true, cancellationToken: cancellationToken));
    }

    public async Task<TaskSnapshot> WithdrawAsync(
        WithdrawTaskAssignmentCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        EnsureOperationId(command.OperationId);
        var actor = await RequireActiveAsync(command.ActorEmployeeId, cancellationToken);
        var task = await RequireTaskAsync(command.TaskId, includeArchived: true, cancellationToken: cancellationToken);
        EnsureCanManage(actor, task);
        EnsureTaskOpen(task);
        var assignment = RequireAssignment(task, command.AssignmentId);
        if (await _repository.HasAssignmentOperationAsync(command.AssignmentId, command.OperationId, cancellationToken))
        {
            return Map(task);
        }
        EnsureExpectedVersion(assignment.RowVersion, command.ExpectedRowVersion);

        var now = _timeProvider.GetUtcNow();
        var history = CreateHistory(
            assignment,
            TaskAssignmentStatus.Withdrawn,
            null,
            command.ActorEmployeeId,
            command.OperationId,
            now);
        var audit = CreateAudit(
            command.ActorEmployeeId,
            "TaskAssignmentWithdrawn",
            assignment.Id,
            new { assignment.Status, assignment.AssigneeEmployeeId },
            new { status = TaskAssignmentStatus.Withdrawn, withdrawnByEmployeeId = command.ActorEmployeeId },
            command.CorrelationId,
            now);
        await _repository.TransitionAssignmentAsync(
            task.Id,
            assignment.Id,
            command.ExpectedRowVersion,
            TaskAssignmentStatus.Withdrawn,
            null,
            command.ActorEmployeeId,
            command.OperationId,
            now,
            history,
            audit,
            cancellationToken);
        return Map(await RequireTaskAsync(task.Id, includeArchived: true, cancellationToken: cancellationToken));
    }

    private async Task<TaskSnapshot> TransitionAsync(
        Guid actorEmployeeId,
        Guid taskId,
        Guid assignmentId,
        long expectedRowVersion,
        TaskAssignmentStatus newStatus,
        string? reason,
        Guid operationId,
        Guid correlationId,
        CancellationToken cancellationToken)
    {
        EnsureOperationId(operationId);
        var actor = await RequireActiveAsync(actorEmployeeId, cancellationToken);
        var task = await RequireTaskAsync(taskId, includeArchived: true, cancellationToken: cancellationToken);
        EnsureTaskOpen(task);
        var assignment = RequireAssignment(task, assignmentId);
        if (assignment.AssigneeEmployeeId != actor.EmployeeId)
        {
            throw new TaskAccessDeniedException();
        }

        if (await _repository.HasAssignmentOperationAsync(assignmentId, operationId, cancellationToken))
        {
            return Map(task);
        }
        EnsureExpectedVersion(assignment.RowVersion, expectedRowVersion);

        var now = _timeProvider.GetUtcNow();
        var history = CreateHistory(assignment, newStatus, reason, actor.EmployeeId, operationId, now);
        var audit = CreateAudit(
            actor.EmployeeId,
            $"TaskAssignment{newStatus}",
            assignment.Id,
            new { assignment.Status, assignment.RowVersion },
            new { status = newStatus, reason },
            correlationId,
            now);
        await _repository.TransitionAssignmentAsync(
            task.Id,
            assignment.Id,
            expectedRowVersion,
            newStatus,
            reason,
            actor.EmployeeId,
            operationId,
            now,
            history,
            audit,
            cancellationToken);
        return Map(await RequireTaskAsync(task.Id, includeArchived: true, cancellationToken: cancellationToken));
    }

    private async Task<TaskAuthorizationSnapshot> RequireActiveAsync(
        Guid employeeId,
        CancellationToken cancellationToken)
    {
        var actor = await _authorization.GetAsync(employeeId, cancellationToken);
        if (actor is not { IsActive: true })
        {
            throw new TaskAccessDeniedException();
        }

        return actor;
    }

    private async Task<TaskItem> RequireTaskAsync(
        Guid taskId,
        bool includeArchived,
        CancellationToken cancellationToken) =>
        await _repository.FindAsync(taskId, includeArchived, cancellationToken)
        ?? throw new TaskNotFoundException();

    private void EnsureArchivedAccess(TaskAuthorizationSnapshot actor, bool includeArchived)
    {
        if (includeArchived && !_archivedAccessPolicy.CanViewArchived(actor))
        {
            throw new TaskAccessDeniedException();
        }
    }

    private static TaskVisibilityScope BuildVisibilityScope(TaskAuthorizationSnapshot actor) =>
        new(
            actor.EmployeeId,
            actor.IsCeo || actor.IsGlobalAdministrator,
            actor.HeadDepartmentIds);

    private static void EnsureVisible(TaskVisibilityScope visibility, TaskItem task)
    {
        if (visibility.IsGlobal
            || task.Assignments.Any(assignment =>
                assignment.AssigneeEmployeeId == visibility.EmployeeId
                || (assignment.AssigneeDepartmentIdSnapshot is not null
                    && visibility.HeadDepartmentIds.Contains(assignment.AssigneeDepartmentIdSnapshot.Value))))
        {
            return;
        }

        throw new TaskNotFoundException();
    }

    private static void EnsureCanManage(TaskAuthorizationSnapshot actor, TaskItem task)
    {
        if (actor.IsCeo || actor.IsGlobalAdministrator)
        {
            return;
        }

        if (actor.HeadDepartmentIds.Count == 0
            || task.Assignments.Count == 0
            || task.Assignments.Any(assignment =>
                assignment.AssigneeDepartmentIdSnapshot is null
                || !actor.HeadDepartmentIds.Contains(assignment.AssigneeDepartmentIdSnapshot.Value)))
        {
            throw new TaskAccessDeniedException();
        }
    }

    private static void EnsureTaskOpen(TaskItem task)
    {
        if (task.CancelledAt is not null || task.ArchivedAt is not null)
        {
            throw new TaskAccessDeniedException();
        }
    }

    private static void EnsureTaskNotArchived(TaskItem task)
    {
        if (task.ArchivedAt is not null)
        {
            throw new TaskAccessDeniedException();
        }
    }

    private static TaskAssignment RequireAssignment(TaskItem task, Guid assignmentId) =>
        task.Assignments.SingleOrDefault(assignment => assignment.Id == assignmentId)
        ?? throw new TaskNotFoundException();

    private static Guid[] ValidateAssigneeIds(IReadOnlyCollection<Guid> assigneeEmployeeIds)
    {
        if (assigneeEmployeeIds is null)
        {
            throw new TaskValidationException("At least one distinct active assignee is required.");
        }

        var ids = assigneeEmployeeIds.ToArray();
        if (ids.Length == 0 || ids.Any(id => id == Guid.Empty) || ids.Distinct().Count() != ids.Length)
        {
            throw new TaskValidationException("At least one distinct active assignee is required.");
        }

        return ids;
    }

    private static void EnsureExpectedVersion(long actual, long expected)
    {
        if (actual != expected)
        {
            throw new TaskConcurrencyException();
        }
    }

    private static void EnsureOperationId(Guid operationId)
    {
        if (operationId == Guid.Empty)
        {
            throw new TaskValidationException("A non-empty assignment operation id is required.");
        }
    }

    private static TaskAssignmentStatusHistory CreateHistory(
        TaskAssignment assignment,
        TaskAssignmentStatus newStatus,
        string? reason,
        Guid actorEmployeeId,
        Guid operationId,
        DateTimeOffset changedAt) =>
        new(
            Guid.NewGuid(),
            assignment.Id,
            assignment.Status,
            newStatus,
            actorEmployeeId,
            reason,
            operationId,
            assignment.RowVersion,
            checked(assignment.RowVersion + 1),
            changedAt);

    private TaskSnapshot Map(TaskItem task) => TaskSnapshotMapper.Map(task, _timeProvider.GetUtcNow());

    private static AuditEvent CreateAudit(
        Guid actorEmployeeId,
        string operation,
        Guid targetId,
        object? before,
        object? after,
        Guid correlationId,
        DateTimeOffset occurredAt) =>
        new(
            Guid.NewGuid(),
            actorEmployeeId,
            operation,
            "task",
            targetId,
            before is null ? null : JsonSerializer.Serialize(before),
            after is null ? null : JsonSerializer.Serialize(after),
            correlationId,
            occurredAt);
}

public static class TaskSnapshotMapper
{
    public static TaskSnapshot Map(TaskItem task, DateTimeOffset now)
    {
        var assignments = task.Assignments
            .OrderBy(assignment => assignment.AssignedAt)
            .ThenBy(assignment => assignment.Id)
            .Select(assignment => new TaskAssignmentSnapshot(
                assignment.Id,
                assignment.AssigneeEmployeeId,
                assignment.AssigneeDepartmentIdSnapshot,
                assignment.AssignedByEmployeeId,
                assignment.Status,
                assignment.AssignedAt,
                assignment.AcceptedAt,
                assignment.StartedAt,
                assignment.CompletedAt,
                assignment.RejectedAt,
                assignment.RejectionReason,
                assignment.WithdrawnAt,
                assignment.WithdrawnByEmployeeId,
                assignment.ReplacementAssignmentId,
                assignment.RowVersion,
                CalculateAssignmentTimeline(assignment, task.DeadlineAt, now)))
            .ToArray();
        var activeAssignments = task.Assignments
            .Where(assignment => assignment.Status is not (TaskAssignmentStatus.Withdrawn or TaskAssignmentStatus.Replaced))
            .ToArray();
        var workflowStatus = CalculateWorkflow(task, activeAssignments);
        var timelineStatus = CalculateOverallTimeline(activeAssignments, task.DeadlineAt, now);

        return new TaskSnapshot(
            task.Id,
            task.Title,
            task.Description,
            task.Priority,
            task.DeadlineAt,
            task.TimeZoneId,
            task.CreatedByEmployeeId,
            task.CreatedAt,
            task.UpdatedAt,
            task.CancelledAt,
            task.CancelledByEmployeeId,
            task.ArchivedAt,
            task.RowVersion,
            workflowStatus,
            timelineStatus,
            assignments);
    }

    private static TaskWorkflowStatus CalculateWorkflow(TaskItem task, IReadOnlyCollection<TaskAssignment> activeAssignments)
    {
        if (task.CancelledAt is not null)
        {
            return TaskWorkflowStatus.Cancelled;
        }

        if (activeAssignments.Count > 0 && activeAssignments.All(assignment => assignment.Status == TaskAssignmentStatus.Completed))
        {
            return TaskWorkflowStatus.Completed;
        }

        // An unresolved rejection keeps the aggregate in Rejected until the creator resolves it.
        if (activeAssignments.Any(assignment => assignment.Status == TaskAssignmentStatus.Rejected))
        {
            return TaskWorkflowStatus.Rejected;
        }

        if (activeAssignments.Any(assignment => assignment.Status == TaskAssignmentStatus.InProgress))
        {
            return TaskWorkflowStatus.InProgress;
        }

        if (activeAssignments.Any(assignment => assignment.Status == TaskAssignmentStatus.Accepted))
        {
            return TaskWorkflowStatus.Accepted;
        }

        return TaskWorkflowStatus.PendingAcceptance;
    }

    private static TaskTimelineStatus CalculateAssignmentTimeline(
        TaskAssignment assignment,
        DateTimeOffset deadlineAt,
        DateTimeOffset now) =>
        assignment.Status == TaskAssignmentStatus.Completed && assignment.CompletedAt is not null
            ? assignment.CompletedAt.Value <= deadlineAt
                ? TaskTimelineStatus.CompletedOnTime
                : TaskTimelineStatus.CompletedLate
            : now <= deadlineAt
                ? TaskTimelineStatus.OnTrack
                : TaskTimelineStatus.Overdue;

    private static TaskTimelineStatus CalculateOverallTimeline(
        IReadOnlyCollection<TaskAssignment> activeAssignments,
        DateTimeOffset deadlineAt,
        DateTimeOffset now)
    {
        if (activeAssignments.Count > 0 && activeAssignments.All(assignment =>
                assignment.Status == TaskAssignmentStatus.Completed && assignment.CompletedAt is not null))
        {
            return activeAssignments.All(assignment => assignment.CompletedAt!.Value <= deadlineAt)
                ? TaskTimelineStatus.CompletedOnTime
                : TaskTimelineStatus.CompletedLate;
        }

        return now <= deadlineAt ? TaskTimelineStatus.OnTrack : TaskTimelineStatus.Overdue;
    }
}
