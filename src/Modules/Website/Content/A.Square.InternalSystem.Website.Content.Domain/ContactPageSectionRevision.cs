namespace A.Square.InternalSystem.Website.Content.Domain;

public sealed class ContactPageSectionRevision
{
    public Guid Id { get; set; }

    public Guid ContactPageContentRevisionId { get; set; }

    public required string SectionKind { get; set; }

    public required string Badge { get; set; }

    public required string Title { get; set; }

    public required string Subtitle { get; set; }

    public string? CtaLabel { get; set; }

    public string? BookingTitle { get; set; }

    public string? BookingDescription { get; set; }

    public int DisplayOrder { get; set; }
}
