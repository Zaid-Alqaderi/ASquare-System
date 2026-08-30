namespace A.Square.PublicApi.Modules.Departments.Application;

public interface IGetDepartmentBySlugQuery
{
    Task<DepartmentDetailDto?> ExecuteAsync(
        string slug,
        CancellationToken cancellationToken);
}
