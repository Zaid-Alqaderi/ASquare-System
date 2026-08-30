namespace A.Square.PublicApi.Modules.Departments.Application;

public sealed record ServiceListItemDto(
    string Slug,
    string Title,
    string Description,
    string DepartmentSlug,
    string DepartmentName);
