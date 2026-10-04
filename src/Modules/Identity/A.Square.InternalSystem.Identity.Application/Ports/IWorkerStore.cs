using A.Square.InternalSystem.Identity.Domain.Workers;

namespace A.Square.InternalSystem.Identity.Application.Ports;

public interface IWorkerStore
{
    Task<Worker?> GetActiveBySecretHashAsync(string secretHash, DateTimeOffset now, CancellationToken cancellationToken);
    Task<Worker?> GetByIdAsync(Guid workerId, CancellationToken cancellationToken);
    Task<Worker?> GetByNameAsync(string name, CancellationToken cancellationToken);
    Task AddAsync(Worker worker, CancellationToken cancellationToken);

    /// <summary>Secret Management "Internal / Workers" tab: every worker, name ascending. The set is fixed by deployment, not by this UI.</summary>
    Task<IReadOnlyList<Worker>> ListAsync(CancellationToken cancellationToken);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
