using A.Square.InternalSystem.Application.Abstractions;

namespace A.Square.InternalSystem.Persistence;

public sealed class DatabaseCurrentEmployeeContextResolver(InternalSystemDbContext database)
    : ICurrentEmployeeContextResolver
{
    public async Task<CurrentEmployeeAuthorizationContext?> ResolveAsync(
        ExternalRequestIdentity externalIdentity,
        CancellationToken cancellationToken = default)
    {
        // D-035: the request identity's subject is employees.id. Provider and tenant are vestigial and ignored here, and
        // employee_identity_links is not consulted on this path.
        if (!externalIdentity.IsAuthenticated ||
            !Guid.TryParseExact(externalIdentity.SubjectId, "D", out var employeeId) ||
            employeeId == Guid.Empty)
        {
            return null;
        }

        return await EmployeeAuthorizationContextLoader.LoadActiveAsync(database, employeeId, cancellationToken);
    }
}
