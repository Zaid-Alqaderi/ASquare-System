using A.Square.InternalSystem.Modules.Tasks.Application;
using A.Square.InternalSystem.Modules.Tasks.Domain;

namespace A.Square.InternalSystem.Modules.Tasks.Api;

public sealed record TaskResponse(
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
    IReadOnlyList<TaskAssignmentResponse> Assignments);

public sealed record TaskAssignmentResponse(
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

public static class TaskResponseMapper
{
    public static TaskResponse Map(TaskSnapshot task) =>
        new(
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
            task.WorkflowStatus,
            task.TimelineStatus,
            task.Assignments.Select(Map).ToArray());

    public static TaskAssignmentResponse Map(TaskAssignmentSnapshot assignment) =>
        new(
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
            assignment.TimelineStatus);
}
