namespace A.Square.InternalSystem.Website.Content.Domain;

public sealed class ContactCatalogRevision
{
    public Guid Id { get; set; }

    public Guid ContactCatalogId { get; set; }

    public int SchemaVersion { get; set; }

    public required string ContentChecksum { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public Guid? CreatedByTenantId { get; set; }

    public Guid? CreatedByObjectId { get; set; }
}
