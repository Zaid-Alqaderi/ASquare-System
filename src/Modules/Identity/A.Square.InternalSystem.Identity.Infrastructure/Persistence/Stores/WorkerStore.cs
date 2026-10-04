using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.Workers;
using A.Square.InternalSystem.Persistence.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Identity.Infrastructure.Persistence.Stores;

internal sealed class WorkerStore(IInternalSystemDbSession dbContext) : IWorkerStore
{
    public Task AddAsync(Worker worker, CancellationToken cancellationToken)
    {
        dbContext.Set<Worker>().Add(worker);
        return Task.CompletedTask;
    }

    public Task<Worker?> GetByIdAsync(Guid workerId, CancellationToken cancellationToken) =>
        dbContext.Set<Worker>().SingleOrDefaultAsync(worker => worker.Id == workerId, cancellationToken);

    public Task<Worker?> GetActiveBySecretHashAsync(
        string secretHash,
        DateTimeOffset now,
        CancellationToken cancellationToken) =>
        dbContext.Set<Worker>().SingleOrDefaultAsync(
            worker => worker.Status == WorkerStatus.Active
                && worker.DisabledAt == null
                && (worker.SecretHash == secretHash
                    || (worker.PreviousSecretHash == secretHash
                        && worker.PreviousSecretExpiresAt != null
                        && worker.PreviousSecretExpiresAt > now)),
            cancellationToken);

    public Task<Worker?> GetByNameAsync(string name, CancellationToken cancellationToken) =>
        dbContext.Set<Worker>().SingleOrDefaultAsync(worker => worker.Name == name, cancellationToken);

    public async Task<IReadOnlyList<Worker>> ListAsync(CancellationToken cancellationToken) =>
        await dbContext.Set<Worker>().OrderBy(worker => worker.Name).ToListAsync(cancellationToken);

    public Task SaveChangesAsync(CancellationToken cancellationToken) =>
        dbContext.SaveChangesAsync(cancellationToken);
}
