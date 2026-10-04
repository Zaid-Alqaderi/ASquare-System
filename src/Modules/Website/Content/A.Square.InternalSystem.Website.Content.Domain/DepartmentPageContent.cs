using A.Square.InternalSystem.Domain.Abstractions;

namespace A.Square.InternalSystem.Website.Content.Domain;

public sealed class DepartmentPageContent : IOptimisticallyConcurrent
{
    public Guid Id { get; set; }

    public Guid OrganizationDepartmentId { get; set; }

    public required string Name { get; set; }

    public required string Slug { get; set; }

    public string? PublicRouteKey { get; set; }

    public required string Summary { get; set; }

    public required string Description { get; set; }

    public bool IsPublished { get; set; }

    public int DisplayOrder { get; set; }

    public Guid? ActiveDraftRevisionId { get; set; }

    public Guid? PublishedRevisionId { get; set; }

    public Guid? PublishedEventId { get; set; }

    public DepartmentRevision? ActiveDraftRevision { get; set; }

    public DepartmentRevision? PublishedRevision { get; set; }

    public bool IsArchived { get; set; }

    public Guid RowVersion { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
