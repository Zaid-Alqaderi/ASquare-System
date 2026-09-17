namespace A.Square.InternalSystem.Website.Content.Domain;

public sealed class LegalDocumentRevision
{
    public Guid Id { get; set; }

    public Guid LegalDocumentId { get; set; }

    public int SchemaVersion { get; set; }

    public required string ContentChecksum { get; set; }

    public required string Eyebrow { get; set; }

    public required string Title { get; set; }

    public required string Introduction { get; set; }

    public required string LastUpdatedLabel { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public Guid? CreatedByTenantId { get; set; }

    public Guid? CreatedByObjectId { get; set; }
}
