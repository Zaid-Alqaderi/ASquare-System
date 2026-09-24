using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.Employees;

namespace A.Square.InternalSystem.Identity.Application.Employees.ListEmployees;

public sealed record EmployeeDirectoryItem(
    Guid EmployeeId,
    string Email,
    string FirstName,
    string LastName,
    EmployeeStatus Status,
    Guid? DepartmentId,
    DateTimeOffset? LastActivationSentAt);

public interface IListEmployees
{
    Task<IdentityResult<IReadOnlyList<EmployeeDirectoryItem>>> ExecuteAsync(CancellationToken cancellationToken);
}

public sealed class ListEmployeesHandler(IEmployeeQueries employeeQueries) : IListEmployees
{
    public async Task<IdentityResult<IReadOnlyList<EmployeeDirectoryItem>>> ExecuteAsync(
        CancellationToken cancellationToken)
    {
        var employees = await employeeQueries.ListDirectoryAsync(cancellationToken);
        return IdentityResult<IReadOnlyList<EmployeeDirectoryItem>>.Success(employees);
    }
}
