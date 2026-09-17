namespace A.Square.InternalSystem.Services.Domain;

public sealed class ServiceCatalogEntry
{
    public Guid Id { get; set; }

    public Guid ServiceCatalogRevisionId { get; set; }

    public Guid DepartmentId { get; set; }

    public Guid ServiceId { get; set; }

    public int DisplayOrder { get; set; }
}
