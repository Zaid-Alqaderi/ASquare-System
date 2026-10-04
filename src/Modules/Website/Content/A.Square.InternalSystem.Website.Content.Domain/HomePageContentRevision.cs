namespace A.Square.InternalSystem.Website.Content.Domain;

public sealed class HomePageContentRevision
{
    public Guid Id { get; set; }

    public Guid HomePageContentId { get; set; }

    public int SchemaVersion { get; set; }

    public required string ContentChecksum { get; set; }

    public string? HeroHeadline { get; set; }

    public string? HeroBody { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public Guid? CreatedByTenantId { get; set; }

    public Guid? CreatedByObjectId { get; set; }
}
