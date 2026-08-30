namespace A.Square.PublicApi.Modules.CompanyContent.Domain;

public sealed class ContactCatalogEntry
{
    public Guid Id { get; set; }

    public Guid ContactCatalogRevisionId { get; set; }

    public Guid ContactChannelId { get; set; }

    public int DisplayOrder { get; set; }
}
