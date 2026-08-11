namespace A.Square.PublicApi.Modules.Departments.Application;

public interface IListDepartmentsQuery
{
    Task<IReadOnlyList<DepartmentListItemDto>> ExecuteAsync(CancellationToken cancellationToken);
}
