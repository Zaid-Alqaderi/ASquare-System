namespace A.Square.PublicApi.Modules.CompanyContent.Domain;

public sealed class ContactCatalog
{
    public Guid Id { get; set; }

    public Guid CompanyProfileId { get; set; }

    public Guid? ActiveDraftRevisionId { get; set; }

    public Guid? PublishedRevisionId { get; set; }

    public Guid? PublishedEventId { get; set; }

    public ContactCatalogRevision? ActiveDraftRevision { get; set; }

    public ContactCatalogRevision? PublishedRevision { get; set; }

    public bool IsArchived { get; set; }

    public long RowVersion { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
