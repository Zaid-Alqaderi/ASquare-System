namespace A.Square.InternalSystem.Website.Content.Domain;

public sealed class ContactCatalogEntry
{
    public Guid Id { get; set; }

    public Guid ContactCatalogRevisionId { get; set; }

    public Guid ContactChannelId { get; set; }

    public int DisplayOrder { get; set; }
}
