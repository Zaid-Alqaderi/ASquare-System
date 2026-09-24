using A.Square.InternalSystem.Domain.Abstractions;

namespace A.Square.InternalSystem.Website.Content.Domain;

/// <summary>
/// Root aggregate for one public legal document (one row per <see cref="LegalDocumentKinds"/> value).
/// </summary>
public sealed class LegalDocument : IOptimisticallyConcurrent
{
    public Guid Id { get; set; }

    public required string Kind { get; set; }

    public bool IsPublished { get; set; }

    public Guid? ActiveDraftRevisionId { get; set; }

    public Guid? PublishedRevisionId { get; set; }

    public Guid? PublishedEventId { get; set; }

    public LegalDocumentRevision? ActiveDraftRevision { get; set; }

    public LegalDocumentRevision? PublishedRevision { get; set; }

    public bool IsArchived { get; set; }

    public Guid RowVersion { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
