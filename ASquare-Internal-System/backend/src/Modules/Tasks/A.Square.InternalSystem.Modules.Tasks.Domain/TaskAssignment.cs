namespace A.Square.InternalSystem.Modules.Tasks.Domain;

public sealed class TaskAssignment
{
    private TaskAssignment()
    {
    }

    public TaskAssignment(
        Guid id,
        Guid taskId,
        Guid assigneeEmployeeId,
        Guid? assigneeDepartmentIdSnapshot,
        Guid assignedByEmployeeId,
        DateTimeOffset assignedAt)
    {
        Id = id;
        TaskId = taskId;
        AssigneeEmployeeId = assigneeEmployeeId;
        AssigneeDepartmentIdSnapshot = assigneeDepartmentIdSnapshot;
        Status = TaskAssignmentStatus.PendingAcceptance;
        AssignedByEmployeeId = assignedByEmployeeId;
        AssignedAt = assignedAt;
        RowVersion = 1;
    }

    public Guid Id { get; private set; }

    public Guid TaskId { get; private set; }

    public Guid AssigneeEmployeeId { get; private set; }

    public Guid? AssigneeDepartmentIdSnapshot { get; private set; }

    public TaskAssignmentStatus Status { get; private set; }

    public Guid AssignedByEmployeeId { get; private set; }

    public DateTimeOffset AssignedAt { get; private set; }

    public DateTimeOffset? AcceptedAt { get; private set; }

    public DateTimeOffset? StartedAt { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    public DateTimeOffset? RejectedAt { get; private set; }

    public string? RejectionReason { get; private set; }

    public DateTimeOffset? WithdrawnAt { get; private set; }

    public Guid? WithdrawnByEmployeeId { get; private set; }

    public Guid? ReplacementAssignmentId { get; private set; }

    public long RowVersion { get; private set; }

    public TaskItem Task { get; private set; } = null!;

    public long Accept(DateTimeOffset acceptedAt)
    {
        EnsureStatus(TaskAssignmentStatus.PendingAcceptance);
        Status = TaskAssignmentStatus.Accepted;
        AcceptedAt = acceptedAt;
        return IncrementVersion();
    }

    public long Reject(string reason, DateTimeOffset rejectedAt)
    {
        EnsureStatus(TaskAssignmentStatus.PendingAcceptance);
        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new TaskDomainException("A rejection reason is required.");
        }

        Status = TaskAssignmentStatus.Rejected;
        RejectedAt = rejectedAt;
        RejectionReason = reason;
        return IncrementVersion();
    }

    public long Start(DateTimeOffset startedAt)
    {
        EnsureStatus(TaskAssignmentStatus.Accepted);
        Status = TaskAssignmentStatus.InProgress;
        StartedAt = startedAt;
        return IncrementVersion();
    }

    public long Complete(DateTimeOffset completedAt)
    {
        EnsureStatus(TaskAssignmentStatus.InProgress);
        Status = TaskAssignmentStatus.Completed;
        CompletedAt = completedAt;
        return IncrementVersion();
    }

    public long Withdraw(Guid withdrawnByEmployeeId, DateTimeOffset withdrawnAt)
    {
        if (Status is TaskAssignmentStatus.Completed or TaskAssignmentStatus.Withdrawn or TaskAssignmentStatus.Replaced)
        {
            throw new TaskDomainException("This assignment cannot be withdrawn.");
        }

        Status = TaskAssignmentStatus.Withdrawn;
        WithdrawnAt = withdrawnAt;
        WithdrawnByEmployeeId = withdrawnByEmployeeId;
        return IncrementVersion();
    }

    public long ReplaceWith(Guid replacementAssignmentId)
    {
        if (Status is TaskAssignmentStatus.Completed or TaskAssignmentStatus.Withdrawn or TaskAssignmentStatus.Replaced)
        {
            throw new TaskDomainException("This assignment cannot be replaced.");
        }

        Status = TaskAssignmentStatus.Replaced;
        ReplacementAssignmentId = replacementAssignmentId;
        return IncrementVersion();
    }

    private void EnsureStatus(TaskAssignmentStatus expected)
    {
        if (Status != expected)
        {
            throw new TaskDomainException($"Assignment status {Status} cannot transition to the requested status.");
        }
    }

    private long IncrementVersion()
    {
        RowVersion++;
        return RowVersion;
    }
}
