using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.Workers;
using A.Square.InternalSystem.Persistence;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Identity.Infrastructure.Persistence.Stores;

internal sealed class WorkerStore(InternalSystemDbContext dbContext) : IWorkerStore
{
    public Task AddAsync(Worker worker, CancellationToken cancellationToken)
    {
        dbContext.Set<Worker>().Add(worker);
        return Task.CompletedTask;
    }

    public Task<Worker?> GetActiveBySecretHashAsync(string secretHash, CancellationToken cancellationToken) =>
        dbContext.Set<Worker>().SingleOrDefaultAsync(
            worker => worker.SecretHash == secretHash
                && worker.Status == WorkerStatus.Active
                && worker.DisabledAt == null,
            cancellationToken);

    public Task<Worker?> GetByNameAsync(string name, CancellationToken cancellationToken) =>
        dbContext.Set<Worker>().SingleOrDefaultAsync(worker => worker.Name == name, cancellationToken);

    public Task SaveChangesAsync(CancellationToken cancellationToken) =>
        dbContext.SaveChangesAsync(cancellationToken);
}
