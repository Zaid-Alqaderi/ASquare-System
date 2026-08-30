namespace A.Square.PublicApi.Modules.Departments.Domain;

public sealed class ServiceRevision
{
    public Guid Id { get; set; }

    public Guid ServiceId { get; set; }

    public int SchemaVersion { get; set; }

    public required string ContentChecksum { get; set; }

    public required string Title { get; set; }

    public required string Description { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public Guid? CreatedByTenantId { get; set; }

    public Guid? CreatedByObjectId { get; set; }
}
