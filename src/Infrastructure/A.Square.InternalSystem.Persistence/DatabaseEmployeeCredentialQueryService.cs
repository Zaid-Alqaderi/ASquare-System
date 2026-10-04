using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Identity.Domain.Credentials;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Persistence;

/// <summary>
/// Identity's read contract for Employment Portal (D-028): whether an employee has an active credential. It replaces
/// the Employment Portal gate that used to read <c>employee_identity_links</c>. Implemented in central Persistence
/// (D-016), like the identity-link query it supersedes.
/// </summary>
public sealed class DatabaseEmployeeCredentialQueryService(InternalSystemDbContext database)
    : IEmployeeCredentialQueryService
{
    public Task<bool> HasActiveCredentialAsync(Guid employeeId, CancellationToken cancellationToken = default) =>
        database.Set<EmployeeCredential>()
            .AsNoTracking()
            .AnyAsync(
                credential => credential.EmployeeId == employeeId && credential.RevokedAt == null,
                cancellationToken);
}
