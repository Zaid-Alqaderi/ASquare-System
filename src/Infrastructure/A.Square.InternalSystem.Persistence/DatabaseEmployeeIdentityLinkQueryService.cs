using A.Square.InternalSystem.Application.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Persistence;

public sealed class DatabaseEmployeeIdentityLinkQueryService(InternalSystemDbContext database)
    : IEmployeeIdentityLinkQueryService
{
    public Task<bool> HasActiveIdentityLinkAsync(Guid employeeId, CancellationToken cancellationToken = default) =>
        database.EmployeeIdentityLinks.AsNoTracking()
            .AnyAsync(
                link => link.EmployeeId == employeeId && link.UnlinkedAt == null,
                cancellationToken);
}
