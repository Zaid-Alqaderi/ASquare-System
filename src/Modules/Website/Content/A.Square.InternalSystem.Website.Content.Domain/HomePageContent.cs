using A.Square.InternalSystem.Domain.Abstractions;

namespace A.Square.InternalSystem.Website.Content.Domain;

/// <summary>
/// Singleton root for the public website home-page editorial content.
/// </summary>
public sealed class HomePageContent : IOptimisticallyConcurrent
{
    public Guid Id { get; set; }

    public short SingletonKey { get; set; }

    public Guid? ActiveDraftRevisionId { get; set; }

    public Guid? PublishedRevisionId { get; set; }

    public Guid? PublishedEventId { get; set; }

    public HomePageContentRevision? ActiveDraftRevision { get; set; }

    public HomePageContentRevision? PublishedRevision { get; set; }

    public bool IsArchived { get; set; }

    public Guid RowVersion { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
