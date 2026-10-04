namespace A.Square.InternalSystem.Website.Content.Domain;

public sealed class PortfolioMedia
{
    public Guid Id { get; set; }

    public Guid PortfolioItemId { get; set; }

    public required string StorageKey { get; set; }

    public required string MediaType { get; set; }

    public required string AltText { get; set; }

    public int DisplayOrder { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
