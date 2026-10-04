using A.Square.InternalSystem.Website.Content.Application.Contracts;
using A.Square.InternalSystem.Website.Content.Application.Ports;

namespace A.Square.InternalSystem.Website.Content.Application.Departments.GetDepartmentBySlug;

public interface IGetDepartmentBySlug
{
    Task<DepartmentDetailDto?> ExecuteAsync(string slug, CancellationToken cancellationToken);
}

public sealed class GetDepartmentBySlugHandler(IPublishedWebsiteContentQueries queries) : IGetDepartmentBySlug
{
    public Task<DepartmentDetailDto?> ExecuteAsync(string slug, CancellationToken cancellationToken) =>
        queries.GetDepartmentBySlugAsync(slug, cancellationToken);
}
