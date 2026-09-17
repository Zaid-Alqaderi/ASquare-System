namespace A.Square.InternalSystem.Website.Content.Domain;

/// <summary>
/// Singleton root for the public website /contact page editorial content.
/// </summary>
public sealed class ContactPageContent
{
    public Guid Id { get; set; }

    public short SingletonKey { get; set; }

    public Guid? ActiveDraftRevisionId { get; set; }

    public Guid? PublishedRevisionId { get; set; }

    public Guid? PublishedEventId { get; set; }

    public ContactPageContentRevision? ActiveDraftRevision { get; set; }

    public ContactPageContentRevision? PublishedRevision { get; set; }

    public bool IsArchived { get; set; }

    public long RowVersion { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
