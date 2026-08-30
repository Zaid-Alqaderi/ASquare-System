namespace A.Square.PublicApi.Modules.Portfolio.Domain;

public sealed class PortfolioItem
{
    public Guid Id { get; set; }

    public Guid DepartmentId { get; set; }

    public required string Title { get; set; }

    public required string Summary { get; set; }

    public required string Details { get; set; }

    public string? ExternalUrl { get; set; }

    public DateOnly? CompletedOn { get; set; }

    public bool IsFeatured { get; set; }

    public bool IsPublished { get; set; }

    public int DisplayOrder { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
