namespace A.Square.PublicApi.Modules.Portfolio.Application;

public sealed record PortfolioPageDto(
    IReadOnlyList<PortfolioListItemDto> Items,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages);
