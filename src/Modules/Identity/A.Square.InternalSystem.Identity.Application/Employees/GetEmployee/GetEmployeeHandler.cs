using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.Employees;

namespace A.Square.InternalSystem.Identity.Application.Employees.GetEmployee;

public sealed record EmployeeDetails(
    Guid EmployeeId,
    string Email,
    string FirstName,
    string LastName,
    EmployeeStatus Status,
    Guid? DepartmentId,
    bool MfaEnabled,
    DateTimeOffset CreatedAt,
    DateTimeOffset? LastLoginAt);

public interface IGetEmployee
{
    Task<IdentityResult<EmployeeDetails>> ExecuteAsync(Guid employeeId, CancellationToken cancellationToken);
}

public sealed class GetEmployeeHandler(IEmployeeStore employees) : IGetEmployee
{
    public async Task<IdentityResult<EmployeeDetails>> ExecuteAsync(
        Guid employeeId,
        CancellationToken cancellationToken)
    {
        var employee = await employees.GetByIdAsync(employeeId, cancellationToken);
        if (employee is null)
        {
            return IdentityResult<EmployeeDetails>.Failure(IdentityErrorCodes.NotFound, "Employee was not found.");
        }

        return IdentityResult<EmployeeDetails>.Success(new EmployeeDetails(
            employee.Id,
            employee.Email,
            employee.FirstName,
            employee.LastName,
            employee.Status,
            employee.DepartmentId,
            employee.MfaEnabled,
            employee.CreatedAt,
            employee.LastLoginAt));
    }
}
