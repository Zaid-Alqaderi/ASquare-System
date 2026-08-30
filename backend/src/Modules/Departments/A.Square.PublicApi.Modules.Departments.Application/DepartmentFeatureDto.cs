namespace A.Square.PublicApi.Modules.Departments.Application;

public sealed record DepartmentFeatureDto(
    string Title,
    string? Description,
    int DisplayOrder);
