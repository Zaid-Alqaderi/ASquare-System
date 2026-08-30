namespace A.Square.PublicApi.Modules.Departments.Application;

public sealed record DepartmentListItemDto(
    string PublicRouteKey,
    string Slug,
    string Name,
    string Summary,
    int DisplayOrder);
