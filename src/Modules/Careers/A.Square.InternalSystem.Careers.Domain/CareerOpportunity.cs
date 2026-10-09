using A.Square.InternalSystem.Domain.Abstractions;

namespace A.Square.InternalSystem.Careers.Domain;

public sealed class CareerOpportunity : IOptimisticallyConcurrent
{
    public Guid Id { get; set; }

    public Guid DepartmentId { get; set; }

    public required string Title { get; set; }

    public required string Slug { get; set; }

    public required string Summary { get; set; }

    public required string Description { get; set; }

    public required string EngagementType { get; set; }

    public required string Status { get; set; }

    public DateTimeOffset? PublishedAt { get; set; }

    public DateTimeOffset? Deadline { get; set; }

    public int DisplayOrder { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public Guid RowVersion { get; set; }
}
