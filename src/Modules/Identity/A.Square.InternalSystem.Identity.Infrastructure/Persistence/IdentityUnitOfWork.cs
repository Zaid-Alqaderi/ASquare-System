using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Persistence.Abstractions;

namespace A.Square.InternalSystem.Identity.Infrastructure.Persistence;

internal sealed class IdentityUnitOfWork(IInternalSystemDbSession dbContext) : IIdentityUnitOfWork
{
    public Task SaveChangesAsync(CancellationToken cancellationToken) => dbContext.SaveChangesAsync(cancellationToken);
}
