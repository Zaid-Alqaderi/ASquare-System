namespace A.Square.InternalSystem.Website.Content.Domain;

public sealed class DepartmentCatalogEntry
{
    public Guid Id { get; set; }

    public Guid DepartmentCatalogRevisionId { get; set; }

    public Guid DepartmentId { get; set; }

    public int DisplayOrder { get; set; }
}
