namespace A.Square.InternalSystem.Modules.Tasks.Domain;

public sealed class TaskAssignmentStatusHistory
{
    private TaskAssignmentStatusHistory()
    {
    }

    public TaskAssignmentStatusHistory(
        Guid id,
        Guid taskAssignmentId,
        TaskAssignmentStatus previousStatus,
        TaskAssignmentStatus newStatus,
        Guid changedByEmployeeId,
        string? reason,
        Guid operationId,
        long versionBefore,
        long versionAfter,
        DateTimeOffset changedAt)
    {
        Id = id;
        TaskAssignmentId = taskAssignmentId;
        PreviousStatus = previousStatus;
        NewStatus = newStatus;
        ChangedByEmployeeId = changedByEmployeeId;
        Reason = reason;
        OperationId = operationId;
        VersionBefore = versionBefore;
        VersionAfter = versionAfter;
        ChangedAt = changedAt;
    }

    public Guid Id { get; private set; }

    public Guid TaskAssignmentId { get; private set; }

    public TaskAssignmentStatus PreviousStatus { get; private set; }

    public TaskAssignmentStatus NewStatus { get; private set; }

    public Guid ChangedByEmployeeId { get; private set; }

    public string? Reason { get; private set; }

    public Guid OperationId { get; private set; }

    public long VersionBefore { get; private set; }

    public long VersionAfter { get; private set; }

    public DateTimeOffset ChangedAt { get; private set; }

    public TaskAssignment TaskAssignment { get; private set; } = null!;
}
