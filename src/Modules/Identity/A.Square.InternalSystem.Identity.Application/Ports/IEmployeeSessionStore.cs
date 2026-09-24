using A.Square.InternalSystem.Identity.Domain.Sessions;

namespace A.Square.InternalSystem.Identity.Application.Ports;

public interface IEmployeeSessionStore
{
    Task AddAsync(EmployeeSession session, CancellationToken cancellationToken);
    Task<EmployeeSession?> GetByIdAsync(Guid sessionId, CancellationToken cancellationToken);
    Task<EmployeeSession?> GetActiveByRefreshHashAsync(string refreshHash, CancellationToken cancellationToken);
    Task<IReadOnlyList<EmployeeSession>> ListActiveByEmployeeIdAsync(Guid employeeId, CancellationToken cancellationToken);
}
