namespace A.Square.InternalSystem.Website.Content.Domain;

public sealed class DepartmentRevision
{
    public Guid Id { get; set; }

    public Guid DepartmentId { get; set; }

    public int SchemaVersion { get; set; }

    public required string ContentChecksum { get; set; }

    public required string Name { get; set; }

    public required string Summary { get; set; }

    public required string Description { get; set; }

    public required string Tagline { get; set; }

    public string? ShortDescription { get; set; }

    public string? ListingTitle { get; set; }

    public string? ListingBody { get; set; }

    public string? LeadershipParagraph { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public Guid? CreatedByTenantId { get; set; }

    public Guid? CreatedByObjectId { get; set; }
}
