using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.Employees;
using A.Square.InternalSystem.Persistence.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Identity.Infrastructure.Persistence.Stores;

internal sealed class EmployeeStore(IInternalSystemDbSession dbContext) : IEmployeeStore
{
    public Task AddAsync(Employee employee, CancellationToken cancellationToken)
    {
        dbContext.Set<Employee>().Add(employee);
        return Task.CompletedTask;
    }

    public Task<Employee?> GetByIdAsync(Guid employeeId, CancellationToken cancellationToken) =>
        dbContext.Set<Employee>().SingleOrDefaultAsync(employee => employee.Id == employeeId, cancellationToken);

    public Task<Employee?> GetByIdForUpdateAsync(Guid employeeId, CancellationToken cancellationToken) =>
        dbContext.Set<Employee>()
            .FromSql($"SELECT * FROM internal.identity_employees WHERE id = {employeeId} FOR UPDATE")
            .AsNoTracking()
            .SingleOrDefaultAsync(cancellationToken);

    public Task<int> TryActivatePendingAsync(Guid employeeId, DateTimeOffset now, CancellationToken cancellationToken) =>
        dbContext.Set<Employee>()
            .Where(employee =>
                employee.Id == employeeId
                && employee.Status == EmployeeStatus.Pending
                && employee.OffboardedAt == null)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(employee => employee.Status, EmployeeStatus.Active)
                    .SetProperty(employee => employee.MfaEnabled, true)
                    .SetProperty(employee => employee.AuthenticationVersion, employee => employee.AuthenticationVersion + 1)
                    .SetProperty(employee => employee.UpdatedAt, now),
                cancellationToken);

    public Task SaveChangesAsync(CancellationToken cancellationToken) =>
        dbContext.SaveChangesAsync(cancellationToken);
}
