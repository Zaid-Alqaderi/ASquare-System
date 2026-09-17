namespace A.Square.InternalSystem.Website.Content.Domain;

public sealed class LegalDocumentSectionRevision
{
    public Guid Id { get; set; }

    public Guid LegalDocumentRevisionId { get; set; }

    public required string Title { get; set; }

    public int DisplayOrder { get; set; }
}
