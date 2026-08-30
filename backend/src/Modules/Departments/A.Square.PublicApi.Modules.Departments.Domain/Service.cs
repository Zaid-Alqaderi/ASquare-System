namespace A.Square.PublicApi.Modules.Departments.Domain;

public sealed class Service
{
    public Guid Id { get; set; }

    public Guid DepartmentId { get; set; }

    public required string Slug { get; set; }

    public required string Title { get; set; }

    public required string Description { get; set; }

    public bool IsPublished { get; set; }

    public int DisplayOrder { get; set; }

    public Guid? ActiveDraftRevisionId { get; set; }

    public Guid? PublishedRevisionId { get; set; }

    public Guid? PublishedEventId { get; set; }

    public ServiceRevision? ActiveDraftRevision { get; set; }

    public ServiceRevision? PublishedRevision { get; set; }

    public bool IsArchived { get; set; }

    public long RowVersion { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
