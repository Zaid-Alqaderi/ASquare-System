namespace A.Square.InternalSystem.Website.Content.Domain;

public sealed class CompanyValueRevision
{
    public Guid Id { get; set; }

    public Guid CompanyProfileRevisionId { get; set; }

    public required string Title { get; set; }

    public required string Description { get; set; }

    public int DisplayOrder { get; set; }
}
