namespace A.Square.InternalSystem.Modules.Tasks.Domain;

public sealed class TaskItem
{
    private TaskItem()
    {
    }

    public TaskItem(
        Guid id,
        string title,
        string description,
        TaskPriority priority,
        DateTimeOffset deadlineAt,
        string timeZoneId,
        Guid createdByEmployeeId,
        DateTimeOffset createdAt)
    {
        Id = id;
        Title = title;
        Description = description;
        Priority = priority;
        DeadlineAt = deadlineAt;
        TimeZoneId = timeZoneId;
        CreatedByEmployeeId = createdByEmployeeId;
        CreatedAt = createdAt;
        UpdatedAt = createdAt;
        RowVersion = 1;
    }

    public Guid Id { get; private set; }

    public string Title { get; private set; } = null!;

    public string Description { get; private set; } = null!;

    public TaskPriority Priority { get; private set; }

    public DateTimeOffset DeadlineAt { get; private set; }

    public string TimeZoneId { get; private set; } = null!;

    public Guid CreatedByEmployeeId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public DateTimeOffset? CancelledAt { get; private set; }

    public Guid? CancelledByEmployeeId { get; private set; }

    public DateTimeOffset? ArchivedAt { get; private set; }

    public long RowVersion { get; private set; }

    public ICollection<TaskAssignment> Assignments { get; private set; } = new List<TaskAssignment>();

    public void Update(
        string title,
        string description,
        TaskPriority priority,
        DateTimeOffset deadlineAt,
        string timeZoneId,
        DateTimeOffset updatedAt)
    {
        if (CancelledAt is not null)
        {
            throw new TaskDomainException("A cancelled task cannot be edited.");
        }

        Title = title;
        Description = description;
        Priority = priority;
        DeadlineAt = deadlineAt;
        TimeZoneId = timeZoneId;
        UpdatedAt = updatedAt;
        RowVersion++;
    }

    public void Cancel(Guid actorEmployeeId, DateTimeOffset cancelledAt)
    {
        if (CancelledAt is not null)
        {
            return;
        }

        if (Assignments.Count > 0
            && Assignments.All(assignment => assignment.Status == TaskAssignmentStatus.Completed))
        {
            throw new TaskDomainException("A completed task cannot be cancelled.");
        }

        CancelledAt = cancelledAt;
        CancelledByEmployeeId = actorEmployeeId;
        UpdatedAt = cancelledAt;
        RowVersion++;
    }

    public void Archive(DateTimeOffset archivedAt)
    {
        if (ArchivedAt is null)
        {
            ArchivedAt = archivedAt;
            UpdatedAt = archivedAt;
            RowVersion++;
        }
    }

    public void Restore(DateTimeOffset restoredAt)
    {
        if (ArchivedAt is not null)
        {
            ArchivedAt = null;
            UpdatedAt = restoredAt;
            RowVersion++;
        }
    }
}
