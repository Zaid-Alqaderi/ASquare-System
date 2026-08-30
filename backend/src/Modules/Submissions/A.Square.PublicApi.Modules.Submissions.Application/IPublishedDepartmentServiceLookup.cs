namespace A.Square.PublicApi.Modules.Submissions.Application;

public interface IPublishedDepartmentServiceLookup
{
    Task<PublishedDepartmentSelection?> FindAsync(
        string departmentSlug,
        string? serviceSlug,
        CancellationToken cancellationToken);
}
