namespace A.Square.InternalSystem.Website.Content.Domain;

public sealed class LegalDocumentParagraphRevision
{
    public Guid Id { get; set; }

    public Guid LegalDocumentSectionRevisionId { get; set; }

    public required string Text { get; set; }

    public int DisplayOrder { get; set; }
}
