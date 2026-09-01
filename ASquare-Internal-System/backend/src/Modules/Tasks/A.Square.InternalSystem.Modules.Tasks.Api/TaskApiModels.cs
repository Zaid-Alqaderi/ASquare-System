using A.Square.InternalSystem.Modules.Tasks.Domain;

namespace A.Square.InternalSystem.Modules.Tasks.Api;

public sealed class CreateTaskRequest
{
    public string? Title { get; set; }

    public string? Description { get; set; }

    public TaskPriority Priority { get; set; } = TaskPriority.Normal;

    public DateTimeOffset DeadlineAt { get; set; }

    public string? TimeZoneId { get; set; }

    public Guid[] AssigneeEmployeeIds { get; set; } = [];
}

public sealed class UpdateTaskRequest
{
    public long RowVersion { get; set; }

    public string? Title { get; set; }

    public string? Description { get; set; }

    public TaskPriority Priority { get; set; } = TaskPriority.Normal;

    public DateTimeOffset DeadlineAt { get; set; }

    public string? TimeZoneId { get; set; }
}

public sealed class TaskMutationRequest
{
    public long RowVersion { get; set; }
}

public sealed class TaskAssignmentRejectRequest
{
    public long RowVersion { get; set; }

    public string? Reason { get; set; }
}

public sealed class TaskAssignmentReplaceRequest
{
    public long RowVersion { get; set; }

    public Guid NewAssigneeEmployeeId { get; set; }
}
