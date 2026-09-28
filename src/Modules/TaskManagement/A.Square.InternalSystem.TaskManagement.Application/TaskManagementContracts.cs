using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.TaskManagement.Domain;

namespace A.Square.InternalSystem.TaskManagement.Application;

public sealed record TaskAssignmentDetailDto(
    Guid Id,
    Guid AssigneeEmployeeId,
    Guid? AssigneeDepartmentIdSnapshot,
    Guid AssignedByEmployeeId,
    string Status,
    DateTimeOffset AssignedAt,
    DateTimeOffset? AcceptedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? CompletedAt,
    DateTimeOffset? RejectedAt,
    string? RejectionReason,
    DateTimeOffset? WithdrawnAt,
    Guid? WithdrawnByEmployeeId,
    Guid? ReplacementAssignmentId,
    Guid RowVersion,
    string TimelineStatus);

public sealed record TaskDetailDto(
    Guid Id,
    string Title,
    string? Description,
    string Priority,
    DateTimeOffset DeadlineAt,
    string TimeZoneId,
    Guid CreatedByEmployeeId,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? CancelledAt,
    Guid? CancelledByEmployeeId,
    DateTimeOffset? ArchivedAt,
    Guid? ArchivedByEmployeeId,
    Guid RowVersion,
    string WorkflowStatus,
    string TimelineStatus,
    IReadOnlyList<TaskAssignmentDetailDto> Assignments,
    // Board placement (migration AddProjectLinkToTasks, D-041); null outside any project. Defaulted so every
    // pre-existing positional construction of this record (tests included) keeps compiling unchanged.
    Guid? ProjectId = null,
    Guid? ColumnId = null,
    double? Position = null);

public sealed record TaskListResult(
    IReadOnlyList<TaskDetailDto> Items,
    int Page,
    int PageSize,
    int TotalCount);

public sealed record TaskListQuery(
    int Page,
    int PageSize,
    bool IncludeArchived,
    string? Priority,
    string? TimelineStatus,
    string? AssignmentStatus,
    Guid? AssigneeEmployeeId,
    Guid? DepartmentId,
    DateTimeOffset? DeadlineFrom,
    DateTimeOffset? DeadlineTo,
    // Scopes to one project's board (D-041); the Projects module's board/calendar tabs use this.
    Guid? ProjectId = null);

public sealed record TaskCreateDocument(
    string Title,
    string? Description,
    string Priority,
    DateTimeOffset DeadlineAt,
    string TimeZoneId,
    IReadOnlyList<Guid> AssigneeEmployeeIds,
    // Optional board placement at creation (D-041): set together or not at all (validated on the way in).
    Guid? ProjectId = null,
    Guid? ColumnId = null,
    double? Position = null);

public sealed record TaskUpdateDocument(
    Guid RowVersion,
    string Title,
    string? Description,
    string Priority,
    DateTimeOffset DeadlineAt,
    string TimeZoneId);

public abstract record TaskGetResult
{
    public sealed record Success(TaskDetailDto Task) : TaskGetResult;
    public sealed record NotFound : TaskGetResult;
}

public abstract record TaskCreateResult
{
    public sealed record Success(TaskDetailDto Task) : TaskCreateResult;
    public sealed record ValidationFailed(string Detail) : TaskCreateResult;
    public sealed record Denied : TaskCreateResult;
}

public abstract record TaskMutationResult
{
    public sealed record Success(TaskDetailDto Task) : TaskMutationResult;
    public sealed record NoOp(TaskDetailDto Task) : TaskMutationResult;
    public sealed record ValidationFailed(string Detail) : TaskMutationResult;
    public sealed record DomainConflict(string Detail) : TaskMutationResult;
    public sealed record NotFound : TaskMutationResult;
    public sealed record Denied : TaskMutationResult;
    public sealed record ConcurrencyConflict : TaskMutationResult;
}

public interface ITaskManagementQueryService
{
    Task<TaskListResult> ListAsync(
        CurrentEmployeeAuthorizationContext caller,
        TaskListQuery query,
        CancellationToken cancellationToken = default);

    Task<TaskGetResult> GetByIdAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid taskId,
        CancellationToken cancellationToken = default);
}

public interface ITaskManagementCommandService
{
    /// <summary>
    /// Evaluates create authority before request-body parsing for disclosure safety.
    /// </summary>
    Task<TaskPreAuthResult> EvaluateCreateAccessAsync(
        CurrentEmployeeAuthorizationContext caller,
        CancellationToken cancellationToken = default);

    Task<TaskCreateResult> CreateAsync(
        CurrentEmployeeAuthorizationContext caller,
        TaskCreateDocument document,
        Guid correlationId,
        CancellationToken cancellationToken = default);

    Task<TaskMutationResult> UpdateAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid taskId,
        TaskUpdateDocument document,
        Guid correlationId,
        CancellationToken cancellationToken = default);

    Task<TaskMutationResult> CancelAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid taskId,
        Guid rowVersion,
        Guid correlationId,
        CancellationToken cancellationToken = default);

    Task<TaskMutationResult> ArchiveAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid taskId,
        Guid rowVersion,
        Guid correlationId,
        CancellationToken cancellationToken = default);

    Task<TaskMutationResult> RestoreAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid taskId,
        Guid rowVersion,
        Guid correlationId,
        CancellationToken cancellationToken = default);

    Task<TaskMutationResult> AcceptAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid taskId,
        Guid assignmentId,
        Guid rowVersion,
        Guid operationId,
        Guid correlationId,
        CancellationToken cancellationToken = default);

    Task<TaskMutationResult> RejectAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid taskId,
        Guid assignmentId,
        Guid rowVersion,
        string reason,
        Guid operationId,
        Guid correlationId,
        CancellationToken cancellationToken = default);

    Task<TaskMutationResult> StartAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid taskId,
        Guid assignmentId,
        Guid rowVersion,
        Guid operationId,
        Guid correlationId,
        CancellationToken cancellationToken = default);

    Task<TaskMutationResult> CompleteAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid taskId,
        Guid assignmentId,
        Guid rowVersion,
        Guid operationId,
        Guid correlationId,
        CancellationToken cancellationToken = default);

    Task<TaskMutationResult> WithdrawAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid taskId,
        Guid assignmentId,
        Guid rowVersion,
        Guid operationId,
        Guid correlationId,
        CancellationToken cancellationToken = default);

    Task<TaskMutationResult> ReplaceAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid taskId,
        Guid assignmentId,
        Guid rowVersion,
        Guid newAssigneeEmployeeId,
        Guid operationId,
        Guid correlationId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Evaluates visibility and mutation authority before request-body parsing for disclosure safety.
    /// </summary>
    Task<TaskPreAuthResult> EvaluateMutationAccessAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid taskId,
        TaskMutationKind kind,
        Guid? assignmentId,
        CancellationToken cancellationToken = default);
}

public enum TaskMutationKind
{
    Update,
    Cancel,
    Archive,
    Restore,
    Accept,
    Reject,
    Start,
    Complete,
    Withdraw,
    Replace,
}

public abstract record TaskPreAuthResult
{
    public sealed record Authorized(TaskItem? Task) : TaskPreAuthResult;
    public sealed record NotFound : TaskPreAuthResult;
    public sealed record Denied : TaskPreAuthResult;
}

public static class TaskManagementMapping
{
    public static TaskDetailDto ToDetail(TaskItem task, DateTimeOffset now)
    {
        var assignments = task.Assignments
            .OrderBy(assignment => assignment.AssignedAt)
            .ThenBy(assignment => assignment.Id)
            .Select(assignment => new TaskAssignmentDetailDto(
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
                TaskDerivedStatus.CalculateAssignmentTimeline(assignment, task.DeadlineAt, now)))
            .ToArray();

        return new TaskDetailDto(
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
            task.ArchivedByEmployeeId,
            task.RowVersion,
            TaskDerivedStatus.CalculateWorkflow(task, now),
            TaskDerivedStatus.CalculateOverallTimeline(task, now),
            assignments,
            task.ProjectId,
            task.ColumnId,
            task.Position);
    }
}
