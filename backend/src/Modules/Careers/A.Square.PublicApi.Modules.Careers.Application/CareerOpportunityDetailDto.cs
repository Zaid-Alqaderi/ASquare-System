namespace A.Square.PublicApi.Modules.Careers.Application;

public sealed record CareerOpportunityDetailDto(
    string Title,
    string Slug,
    string Summary,
    string Description,
    string EngagementType,
    DateTimeOffset? Deadline,
    string DepartmentSlug,
    string DepartmentName,
    IReadOnlyList<string> Skills);
