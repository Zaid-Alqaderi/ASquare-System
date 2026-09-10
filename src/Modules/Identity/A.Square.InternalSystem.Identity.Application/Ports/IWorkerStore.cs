using A.Square.InternalSystem.Identity.Domain.Workers;

namespace A.Square.InternalSystem.Identity.Application.Ports;

public interface IWorkerStore
{
    Task<Worker?> GetActiveBySecretHashAsync(string secretHash, CancellationToken cancellationToken);
    Task<Worker?> GetByNameAsync(string name, CancellationToken cancellationToken);
    Task AddAsync(Worker worker, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}
