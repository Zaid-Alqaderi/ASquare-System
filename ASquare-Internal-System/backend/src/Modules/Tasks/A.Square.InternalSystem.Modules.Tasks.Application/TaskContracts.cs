using A.Square.InternalSystem.Modules.Tasks.Domain;

namespace A.Square.InternalSystem.Modules.Tasks.Application;

public sealed record CreateTaskCommand(
    Guid ActorEmployeeId,
    string Title,
    string Description,
    TaskPriority Priority,
    DateTimeOffset DeadlineAt,
    string TimeZoneId,
    IReadOnlyCollection<Guid> AssigneeEmployeeIds,
    Guid CorrelationId);

public sealed record UpdateTaskCommand(
    Guid ActorEmployeeId,
    Guid TaskId,
    long ExpectedRowVersion,
    string Title,
    string Description,
    TaskPriority Priority,
    DateTimeOffset DeadlineAt,
    string TimeZoneId,
    Guid CorrelationId);

public sealed record CancelTaskCommand(
    Guid ActorEmployeeId,
    Guid TaskId,
    long ExpectedRowVersion,
    Guid CorrelationId);

public sealed record ArchiveTaskCommand(
    Guid ActorEmployeeId,
    Guid TaskId,
    long ExpectedRowVersion,
    Guid CorrelationId);

public sealed record RestoreTaskCommand(
    Guid ActorEmployeeId,
    Guid TaskId,
    long ExpectedRowVersion,
    Guid CorrelationId);

public sealed record AcceptTaskAssignmentCommand(
    Guid ActorEmployeeId,
    Guid TaskId,
    Guid AssignmentId,
    long ExpectedRowVersion,
    Guid OperationId,
    Guid CorrelationId);

public sealed record RejectTaskAssignmentCommand(
    Guid ActorEmployeeId,
    Guid TaskId,
    Guid AssignmentId,
    long ExpectedRowVersion,
    string Reason,
    Guid OperationId,
    Guid CorrelationId);

public sealed record StartTaskAssignmentCommand(
    Guid ActorEmployeeId,
    Guid TaskId,
    Guid AssignmentId,
    long ExpectedRowVersion,
    Guid OperationId,
    Guid CorrelationId);

public sealed record CompleteTaskAssignmentCommand(
    Guid ActorEmployeeId,
    Guid TaskId,
    Guid AssignmentId,
    long ExpectedRowVersion,
    Guid OperationId,
    Guid CorrelationId);

public sealed record ReplaceTaskAssignmentCommand(
    Guid ActorEmployeeId,
    Guid TaskId,
    Guid AssignmentId,
    long ExpectedRowVersion,
    Guid NewAssigneeEmployeeId,
    Guid OperationId,
    Guid CorrelationId);

public sealed record WithdrawTaskAssignmentCommand(
    Guid ActorEmployeeId,
    Guid TaskId,
    Guid AssignmentId,
    long ExpectedRowVersion,
    Guid OperationId,
    Guid CorrelationId);

public sealed record TaskAssignmentSnapshot(
    Guid Id,
    Guid AssigneeEmployeeId,
    Guid? AssigneeDepartmentIdSnapshot,
    Guid AssignedByEmployeeId,
    TaskAssignmentStatus Status,
    DateTimeOffset AssignedAt,
    DateTimeOffset? AcceptedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? CompletedAt,
    DateTimeOffset? RejectedAt,
    string? RejectionReason,
    DateTimeOffset? WithdrawnAt,
    Guid? WithdrawnByEmployeeId,
    Guid? ReplacementAssignmentId,
    long RowVersion,
    TaskTimelineStatus TimelineStatus);

public sealed record TaskSnapshot(
    Guid Id,
    string Title,
    string Description,
    TaskPriority Priority,
    DateTimeOffset DeadlineAt,
    string TimeZoneId,
    Guid CreatedByEmployeeId,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? CancelledAt,
    Guid? CancelledByEmployeeId,
    DateTimeOffset? ArchivedAt,
    long RowVersion,
    TaskWorkflowStatus WorkflowStatus,
    TaskTimelineStatus TimelineStatus,
    IReadOnlyList<TaskAssignmentSnapshot> Assignments);

public sealed record TaskDraft(
    string Title,
    string Description,
    TaskPriority Priority,
    DateTimeOffset DeadlineAt,
    string TimeZoneId);
