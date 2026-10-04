using A.Square.InternalSystem.Domain.Abstractions;

namespace A.Square.InternalSystem.TaskManagement.Domain;

public sealed class TaskAssignment : IOptimisticallyConcurrent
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
        DateTimeOffset assignedAt,
        Guid rowVersion)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("An assignment id is required.", nameof(id));
        }

        if (taskId == Guid.Empty)
        {
            throw new ArgumentException("A task id is required.", nameof(taskId));
        }

        if (assigneeEmployeeId == Guid.Empty)
        {
            throw new ArgumentException("An assignee employee id is required.", nameof(assigneeEmployeeId));
        }

        if (assignedByEmployeeId == Guid.Empty)
        {
            throw new ArgumentException("An assigning employee id is required.", nameof(assignedByEmployeeId));
        }

        if (rowVersion == Guid.Empty)
        {
            throw new ArgumentException("A row version is required.", nameof(rowVersion));
        }

        Id = id;
        TaskId = taskId;
        AssigneeEmployeeId = assigneeEmployeeId;
        AssigneeDepartmentIdSnapshot = assigneeDepartmentIdSnapshot;
        Status = TaskAssignmentStatuses.PendingAcceptance;
        AssignedByEmployeeId = assignedByEmployeeId;
        AssignedAt = assignedAt;
        RowVersion = rowVersion;
    }

    public Guid Id { get; private set; }
    public Guid TaskId { get; private set; }
    public Guid AssigneeEmployeeId { get; private set; }
    public Guid? AssigneeDepartmentIdSnapshot { get; private set; }
    public string Status { get; private set; } = null!;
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
    public Guid RowVersion { get; set; }
    public TaskItem Task { get; private set; } = null!;

    public void Accept(DateTimeOffset acceptedAt)
    {
        EnsureStatus(TaskAssignmentStatuses.PendingAcceptance);
        Status = TaskAssignmentStatuses.Accepted;
        AcceptedAt = acceptedAt;
    }

    public void Reject(string reason, DateTimeOffset rejectedAt)
    {
        EnsureStatus(TaskAssignmentStatuses.PendingAcceptance);
        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new TaskDomainException("A rejection reason is required.");
        }

        Status = TaskAssignmentStatuses.Rejected;
        RejectedAt = rejectedAt;
        RejectionReason = reason;
    }

    public void Start(DateTimeOffset startedAt)
    {
        EnsureStatus(TaskAssignmentStatuses.Accepted);
        Status = TaskAssignmentStatuses.InProgress;
        StartedAt = startedAt;
    }

    public void Complete(DateTimeOffset completedAt)
    {
        EnsureStatus(TaskAssignmentStatuses.InProgress);
        Status = TaskAssignmentStatuses.Completed;
        CompletedAt = completedAt;
    }

    public void Withdraw(Guid withdrawnByEmployeeId, DateTimeOffset withdrawnAt)
    {
        if (TaskAssignmentStatuses.IsTerminal(Status))
        {
            throw new TaskDomainException("This assignment cannot be withdrawn.");
        }

        Status = TaskAssignmentStatuses.Withdrawn;
        WithdrawnAt = withdrawnAt;
        WithdrawnByEmployeeId = withdrawnByEmployeeId;
    }

    public void ReplaceWith(Guid replacementAssignmentId)
    {
        if (TaskAssignmentStatuses.IsTerminal(Status))
        {
            throw new TaskDomainException("This assignment cannot be replaced.");
        }

        if (replacementAssignmentId == Guid.Empty)
        {
            throw new TaskDomainException("A replacement assignment id is required.");
        }

        if (replacementAssignmentId == Id)
        {
            throw new TaskDomainException("An assignment cannot replace itself.");
        }

        Status = TaskAssignmentStatuses.Replaced;
        ReplacementAssignmentId = replacementAssignmentId;
    }

    private void EnsureStatus(string expected)
    {
        if (!string.Equals(Status, expected, StringComparison.Ordinal))
        {
            throw new TaskDomainException(
                $"Assignment status {Status} cannot transition to the requested status.");
        }
    }
}
