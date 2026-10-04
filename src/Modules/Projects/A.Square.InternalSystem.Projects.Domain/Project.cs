using A.Square.InternalSystem.Domain.Abstractions;

namespace A.Square.InternalSystem.Projects.Domain;

public sealed class Project : IOptimisticallyConcurrent
{
    private Project()
    {
    }

    public Project(
        Guid id,
        string name,
        string? description,
        Guid ownerId,
        Guid? departmentId,
        Guid createdBy,
        DateOnly? startDate,
        DateOnly? endDate,
        DateTimeOffset createdAt,
        Guid rowVersion)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("A project id is required.", nameof(id));
        }

        if (ownerId == Guid.Empty)
        {
            throw new ArgumentException("An owner employee id is required.", nameof(ownerId));
        }

        if (createdBy == Guid.Empty)
        {
            throw new ArgumentException("A creator employee id is required.", nameof(createdBy));
        }

        if (rowVersion == Guid.Empty)
        {
            throw new ArgumentException("A row version is required.", nameof(rowVersion));
        }

        if (startDate is not null && endDate is not null && endDate < startDate)
        {
            throw new ArgumentException("A project cannot end before it starts.", nameof(endDate));
        }

        Id = id;
        Name = name;
        Description = description;
        Status = ProjectStatuses.Planning;
        OwnerId = ownerId;
        DepartmentId = departmentId;
        CreatedBy = createdBy;
        StartDate = startDate;
        EndDate = endDate;
        CreatedAt = createdAt;
        RowVersion = rowVersion;
    }

    public Guid Id { get; private set; }
    public string Name { get; set; } = null!;
    public string? Description { get; set; }
    public string Status { get; set; } = null!;

    /// <summary>The owning employee (<c>employees.id</c>).</summary>
    public Guid OwnerId { get; set; }

    /// <summary>Optional owning department (<c>departments.id</c>); null for a company-wide project.</summary>
    public Guid? DepartmentId { get; set; }

    /// <summary>The employee who created the project (<c>employees.id</c>); distinct from <see cref="OwnerId"/>,
    /// which may be reassigned.</summary>
    public Guid CreatedBy { get; private set; }

    public DateOnly? StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? ArchivedAt { get; private set; }

    public Guid RowVersion { get; set; }

    public bool IsArchived => ArchivedAt is not null;

    public void Cancel()
    {
        Status = ProjectStatuses.Cancelled;
    }

    public void Archive(DateTimeOffset archivedAt)
    {
        ArchivedAt ??= archivedAt;
    }

    public void Restore()
    {
        ArchivedAt = null;
    }
}
