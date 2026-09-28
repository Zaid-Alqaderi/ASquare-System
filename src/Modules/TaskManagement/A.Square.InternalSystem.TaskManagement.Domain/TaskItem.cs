using A.Square.InternalSystem.Domain.Abstractions;

namespace A.Square.InternalSystem.TaskManagement.Domain;

public sealed class TaskItem : IOptimisticallyConcurrent
{
    private TaskItem()
    {
    }

    public TaskItem(
        Guid id,
        string title,
        string? description,
        string priority,
        DateTimeOffset deadlineAt,
        string timeZoneId,
        Guid createdByEmployeeId,
        DateTimeOffset createdAt,
        Guid rowVersion)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("A task id is required.", nameof(id));
        }

        if (createdByEmployeeId == Guid.Empty)
        {
            throw new ArgumentException("A creator employee id is required.", nameof(createdByEmployeeId));
        }

        if (rowVersion == Guid.Empty)
        {
            throw new ArgumentException("A row version is required.", nameof(rowVersion));
        }

        if (!TaskPriorities.All.Contains(priority))
        {
            throw new ArgumentException("Task priority is invalid.", nameof(priority));
        }

        Id = id;
        Title = title;
        Description = description;
        Priority = priority;
        DeadlineAt = deadlineAt;
        TimeZoneId = timeZoneId;
        CreatedByEmployeeId = createdByEmployeeId;
        CreatedAt = createdAt;
        UpdatedAt = createdAt;
        RowVersion = rowVersion;
        Assignments = [];
    }

    public Guid Id { get; private set; }
    public string Title { get; set; } = null!;
    public string? Description { get; set; }
    public string Priority { get; set; } = null!;
    public DateTimeOffset DeadlineAt { get; set; }
    public string TimeZoneId { get; set; } = null!;
    public Guid CreatedByEmployeeId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? CancelledAt { get; set; }
    public Guid? CancelledByEmployeeId { get; set; }
    public DateTimeOffset? ArchivedAt { get; set; }
    public Guid? ArchivedByEmployeeId { get; set; }
    public Guid RowVersion { get; set; }

    /// <summary>The owning project (<c>projects.id</c>); null for tasks outside any project.</summary>
    public Guid? ProjectId { get; set; }

    /// <summary>The project board column the task sits in (<c>project_board_columns.id</c>).</summary>
    public Guid? ColumnId { get; set; }

    /// <summary>Order of the task within its board column; new columns default to 0.</summary>
    public double? Position { get; set; }

    public List<TaskAssignment> Assignments { get; private set; } = null!;

    public bool IsArchived => ArchivedAt is not null;
    public bool IsCancelled => CancelledAt is not null;

    public void ApplyUpdate(
        string title,
        string? description,
        string priority,
        DateTimeOffset deadlineAt,
        string timeZoneId,
        DateTimeOffset updatedAt)
    {
        if (IsCancelled)
        {
            throw new TaskDomainException("A cancelled task cannot be edited.");
        }

        if (IsArchived)
        {
            throw new TaskDomainException("An archived task must be restored before it can be updated.");
        }

        if (!TaskPriorities.All.Contains(priority))
        {
            throw new TaskDomainException("Task priority is invalid.");
        }

        Title = title;
        Description = description;
        Priority = priority;
        DeadlineAt = deadlineAt;
        TimeZoneId = timeZoneId;
        UpdatedAt = updatedAt;
    }

    public void Cancel(Guid actorEmployeeId, DateTimeOffset cancelledAt)
    {
        if (IsArchived)
        {
            throw new TaskDomainException("An archived task must be restored before it can be cancelled.");
        }

        if (IsCancelled)
        {
            return;
        }

        var active = Assignments.Where(assignment => TaskAssignmentStatuses.IsActive(assignment.Status)).ToArray();
        if (active.Length > 0 && active.All(assignment =>
                string.Equals(assignment.Status, TaskAssignmentStatuses.Completed, StringComparison.Ordinal)))
        {
            throw new TaskDomainException("A completed task cannot be cancelled.");
        }

        CancelledAt = cancelledAt;
        CancelledByEmployeeId = actorEmployeeId;
        UpdatedAt = cancelledAt;
    }

    public bool TryArchive(Guid actorEmployeeId, DateTimeOffset archivedAt, out string? error)
    {
        error = null;
        if (IsArchived)
        {
            return true;
        }

        var workflow = TaskDerivedStatus.CalculateWorkflow(this, DateTimeOffset.UtcNow);
        if (!string.Equals(workflow, TaskWorkflowStatuses.Cancelled, StringComparison.Ordinal) &&
            !string.Equals(workflow, TaskWorkflowStatuses.Completed, StringComparison.Ordinal))
        {
            error = "Only cancelled or fully completed tasks can be archived.";
            return false;
        }

        ArchivedAt = archivedAt;
        ArchivedByEmployeeId = actorEmployeeId;
        UpdatedAt = archivedAt;
        return true;
    }

    public void Restore(DateTimeOffset restoredAt)
    {
        if (!IsArchived)
        {
            return;
        }

        ArchivedAt = null;
        ArchivedByEmployeeId = null;
        UpdatedAt = restoredAt;
    }
}
