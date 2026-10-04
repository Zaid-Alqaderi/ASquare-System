namespace A.Square.InternalSystem.TaskManagement.Domain;

public sealed class TaskAssignmentStatusHistory
{
    private TaskAssignmentStatusHistory()
    {
    }

    public TaskAssignmentStatusHistory(
        Guid id,
        Guid taskAssignmentId,
        string previousStatus,
        string newStatus,
        Guid changedByEmployeeId,
        string? reason,
        Guid operationId,
        Guid versionBefore,
        Guid versionAfter,
        DateTimeOffset changedAt)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("A history id is required.", nameof(id));
        }

        if (taskAssignmentId == Guid.Empty)
        {
            throw new ArgumentException("A task assignment id is required.", nameof(taskAssignmentId));
        }

        if (changedByEmployeeId == Guid.Empty)
        {
            throw new ArgumentException("A changed-by employee id is required.", nameof(changedByEmployeeId));
        }

        if (operationId == Guid.Empty)
        {
            throw new ArgumentException("An operation id is required.", nameof(operationId));
        }

        if (versionBefore == Guid.Empty || versionAfter == Guid.Empty)
        {
            throw new ArgumentException("History version tokens are required.");
        }

        if (string.Equals(previousStatus, newStatus, StringComparison.Ordinal))
        {
            throw new ArgumentException("History previous and new status must differ.");
        }

        if (versionBefore == versionAfter)
        {
            throw new ArgumentException("History version_before and version_after must differ.");
        }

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
    public string PreviousStatus { get; private set; } = null!;
    public string NewStatus { get; private set; } = null!;
    public Guid ChangedByEmployeeId { get; private set; }
    public string? Reason { get; private set; }
    public Guid OperationId { get; private set; }
    public Guid VersionBefore { get; private set; }
    public Guid VersionAfter { get; set; }
    public DateTimeOffset ChangedAt { get; private set; }
    public TaskAssignment TaskAssignment { get; private set; } = null!;
}
