namespace A.Square.PublicApi.Modules.Portfolio.Application;

public sealed record PortfolioListItemDto(
    string Title,
    string Summary,
    string Details,
    string? ExternalUrl,
    DateOnly? CompletedOn,
    bool IsFeatured,
    string DepartmentSlug,
    string DepartmentName);
