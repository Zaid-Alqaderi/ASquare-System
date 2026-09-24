using A.Square.InternalSystem.Identity.Domain.Employees;

namespace A.Square.InternalSystem.Identity.Application.Ports;

public interface IEmployeeStore
{
    Task AddAsync(Employee employee, CancellationToken cancellationToken);
    Task<Employee?> GetByIdAsync(Guid employeeId, CancellationToken cancellationToken);
    Task<Employee?> GetByIdForUpdateAsync(Guid employeeId, CancellationToken cancellationToken);
    Task<int> TryActivatePendingAsync(Guid employeeId, DateTimeOffset now, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}
