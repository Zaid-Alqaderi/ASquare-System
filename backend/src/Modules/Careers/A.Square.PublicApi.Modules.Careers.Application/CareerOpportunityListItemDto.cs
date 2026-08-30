namespace A.Square.PublicApi.Modules.Careers.Application;

public sealed record CareerOpportunityListItemDto(
    string Title,
    string Slug,
    string Summary,
    string EngagementType,
    DateTimeOffset? Deadline,
    string DepartmentSlug,
    string DepartmentName);
