namespace A.Square.PublicApi.Modules.CompanyContent.Domain;

public sealed class CompanyProfileRevision
{
    public Guid Id { get; set; }

    public Guid CompanyProfileId { get; set; }

    public int SchemaVersion { get; set; }

    public required string ContentChecksum { get; set; }

    public required string Name { get; set; }

    public required string Tagline { get; set; }

    public required string Definition { get; set; }

    public required string Story { get; set; }

    public string? Vision { get; set; }

    public string? HomeHeroHeadline { get; set; }

    public string? HomeHeroBody { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public Guid? CreatedByTenantId { get; set; }

    public Guid? CreatedByObjectId { get; set; }
}
