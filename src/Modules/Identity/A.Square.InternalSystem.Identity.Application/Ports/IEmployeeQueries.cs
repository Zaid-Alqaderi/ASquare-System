using A.Square.InternalSystem.Identity.Domain.Employees;

namespace A.Square.InternalSystem.Identity.Application.Ports;

public interface IEmployeeQueries
{
    Task<Employee?> GetByNormalizedEmailAsync(string normalizedEmail, CancellationToken cancellationToken);
}
