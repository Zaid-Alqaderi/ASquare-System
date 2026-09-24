using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Persistence.Abstractions;

namespace A.Square.InternalSystem.Identity.Infrastructure.Persistence;

internal sealed class IdentityTransaction(IInternalSystemDbSession dbContext) : IIdentityTransaction
{
    public async Task<T> ExecuteAsync<T>(
        Func<CancellationToken, Task<(bool Commit, T Result)>> action,
        CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        var (commit, result) = await action(cancellationToken);
        if (commit)
        {
            await transaction.CommitAsync(cancellationToken);
        }
        else
        {
            await transaction.RollbackAsync(cancellationToken);
        }

        return result;
    }
}
