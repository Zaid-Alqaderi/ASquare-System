using A.Square.InternalSystem.Domain.Abstractions;

namespace A.Square.InternalSystem.Website.Content.Domain;

public sealed class CompanyProfile : IOptimisticallyConcurrent
{
    public Guid Id { get; set; }

    public required string Name { get; set; }

    public required string Tagline { get; set; }

    public required string Definition { get; set; }

    public required string Story { get; set; }

    public string? Mission { get; set; }

    public string? Vision { get; set; }

    public string? ValuesJson { get; set; }

    public bool IsPublished { get; set; }

    public Guid? ActiveDraftRevisionId { get; set; }

    public Guid? PublishedRevisionId { get; set; }

    public Guid? PublishedEventId { get; set; }

    public CompanyProfileRevision? ActiveDraftRevision { get; set; }

    public CompanyProfileRevision? PublishedRevision { get; set; }

    public bool IsArchived { get; set; }

    public Guid RowVersion { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
