namespace A.Square.PublicApi.Modules.Departments.Domain;

public sealed class ServiceCatalog
{
    public Guid Id { get; set; }

    public Guid DepartmentId { get; set; }

    public Guid? ActiveDraftRevisionId { get; set; }

    public Guid? PublishedRevisionId { get; set; }

    public Guid? PublishedEventId { get; set; }

    public ServiceCatalogRevision? ActiveDraftRevision { get; set; }

    public ServiceCatalogRevision? PublishedRevision { get; set; }

    public bool IsArchived { get; set; }

    public long RowVersion { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
