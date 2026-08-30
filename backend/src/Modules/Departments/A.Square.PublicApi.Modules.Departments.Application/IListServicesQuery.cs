namespace A.Square.PublicApi.Modules.Departments.Application;

public interface IListServicesQuery
{
    Task<IReadOnlyList<ServiceListItemDto>?> ExecuteAsync(
        string? departmentSlug,
        CancellationToken cancellationToken);
}
