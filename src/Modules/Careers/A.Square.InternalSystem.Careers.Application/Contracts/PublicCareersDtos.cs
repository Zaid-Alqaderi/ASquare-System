namespace A.Square.InternalSystem.Careers.Application.Contracts;

public sealed record CareerOpportunityListItemDto(
    Guid Id,
    string Title,
    string Slug,
    string Summary,
    string EngagementType,
    string? Deadline,
    string DepartmentSlug,
    string DepartmentName);

public sealed record CareerOpportunityDetailDto(
    string Title,
    string Slug,
    string Summary,
    string Description,
    string EngagementType,
    string? Deadline,
    string DepartmentSlug,
    string DepartmentName,
    IReadOnlyList<string> Skills);

public sealed record CareerOpportunityPageDto(
    IReadOnlyList<CareerOpportunityListItemDto> Items,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages);
