namespace A.Square.PublicApi.Modules.Departments.Application;

public sealed record DepartmentServiceDto(
    string Slug,
    string Title,
    string Description,
    int DisplayOrder);
