namespace A.Square.InternalSystem.Website.Content.Domain;

public sealed class DepartmentCatalogRevision
{
    public Guid Id { get; set; }

    public Guid DepartmentCatalogId { get; set; }

    public int SchemaVersion { get; set; }

    public required string ContentChecksum { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public Guid? CreatedByTenantId { get; set; }

    public Guid? CreatedByObjectId { get; set; }
}
