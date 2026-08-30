namespace A.Square.PublicApi.Modules.Departments.Domain;

public sealed class ServiceCatalogRevision
{
    public Guid Id { get; set; }

    public Guid ServiceCatalogId { get; set; }

    public Guid DepartmentId { get; set; }

    public int SchemaVersion { get; set; }

    public required string ContentChecksum { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public Guid? CreatedByTenantId { get; set; }

    public Guid? CreatedByObjectId { get; set; }
}
