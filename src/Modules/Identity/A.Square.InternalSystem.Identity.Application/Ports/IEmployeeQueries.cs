using A.Square.InternalSystem.Identity.Application.Employees.ListEmployees;
using A.Square.InternalSystem.Identity.Domain.Employees;

namespace A.Square.InternalSystem.Identity.Application.Ports;

public interface IEmployeeQueries
{
    Task<Employee?> GetByNormalizedEmailAsync(string normalizedEmail, CancellationToken cancellationToken);

    Task<IReadOnlyList<EmployeeDirectoryItem>> ListDirectoryAsync(CancellationToken cancellationToken);
}
