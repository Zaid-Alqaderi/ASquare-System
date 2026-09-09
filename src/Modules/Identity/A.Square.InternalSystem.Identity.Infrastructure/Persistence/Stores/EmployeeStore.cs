using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.Employees;
using A.Square.InternalSystem.Persistence;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Identity.Infrastructure.Persistence.Stores;

internal sealed class EmployeeStore(InternalSystemDbContext dbContext) : IEmployeeStore
{
    public Task AddAsync(Employee employee, CancellationToken cancellationToken)
    {
        dbContext.Set<Employee>().Add(employee);
        return Task.CompletedTask;
    }

    public Task<Employee?> GetByIdAsync(Guid employeeId, CancellationToken cancellationToken) =>
        dbContext.Set<Employee>().SingleOrDefaultAsync(employee => employee.Id == employeeId, cancellationToken);

    public Task SaveChangesAsync(CancellationToken cancellationToken) =>
        dbContext.SaveChangesAsync(cancellationToken);
}
