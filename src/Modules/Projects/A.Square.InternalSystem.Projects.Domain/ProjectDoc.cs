using A.Square.InternalSystem.Domain.Abstractions;

namespace A.Square.InternalSystem.Projects.Domain;

public sealed class ProjectDoc : IOptimisticallyConcurrent
{
    private ProjectDoc()
    {
    }

    public ProjectDoc(
        Guid id,
        Guid projectId,
        string title,
        string contentMd,
        Guid createdBy,
        DateTimeOffset updatedAt,
        Guid rowVersion)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("A document id is required.", nameof(id));
        }

        if (projectId == Guid.Empty)
        {
            throw new ArgumentException("A project id is required.", nameof(projectId));
        }

        if (createdBy == Guid.Empty)
        {
            throw new ArgumentException("A creator employee id is required.", nameof(createdBy));
        }

        if (rowVersion == Guid.Empty)
        {
            throw new ArgumentException("A row version is required.", nameof(rowVersion));
        }

        Id = id;
        ProjectId = projectId;
        Title = title;
        ContentMd = contentMd;
        CreatedBy = createdBy;
        UpdatedAt = updatedAt;
        RowVersion = rowVersion;
    }

    public Guid Id { get; private set; }
    public Guid ProjectId { get; private set; }
    public string Title { get; set; } = null!;
    public string ContentMd { get; set; } = null!;

    /// <summary>The authoring employee (<c>employees.id</c>).</summary>
    public Guid CreatedBy { get; private set; }

    public DateTimeOffset UpdatedAt { get; set; }
    public Guid RowVersion { get; set; }
}
