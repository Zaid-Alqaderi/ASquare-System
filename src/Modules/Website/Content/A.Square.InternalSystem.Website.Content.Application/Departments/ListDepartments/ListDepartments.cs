using A.Square.InternalSystem.Website.Content.Application.Contracts;
using A.Square.InternalSystem.Website.Content.Application.Ports;

namespace A.Square.InternalSystem.Website.Content.Application.Departments.ListDepartments;

public interface IListDepartments
{
    Task<IReadOnlyList<DepartmentListItemDto>> ExecuteAsync(CancellationToken cancellationToken);
}

public sealed class ListDepartmentsHandler(IPublishedWebsiteContentQueries queries) : IListDepartments
{
    public Task<IReadOnlyList<DepartmentListItemDto>> ExecuteAsync(CancellationToken cancellationToken) =>
        queries.ListDepartmentsAsync(cancellationToken);
}
