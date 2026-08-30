namespace A.Square.PublicApi.Modules.Careers.Application;

public sealed record CareerOpportunityPageDto(
    IReadOnlyList<CareerOpportunityListItemDto> Items,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages);
