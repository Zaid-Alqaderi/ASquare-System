namespace A.Square.InternalSystem.Website.Content.Domain;

public sealed class PortfolioItem
{
    public Guid Id { get; set; }

    /// <summary>Canonical Organization department (not website CMS page id).</summary>
    public Guid OrganizationDepartmentId { get; set; }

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
