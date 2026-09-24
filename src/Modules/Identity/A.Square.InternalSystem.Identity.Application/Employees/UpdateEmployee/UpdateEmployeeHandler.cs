using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.Employees;

namespace A.Square.InternalSystem.Identity.Application.Employees.UpdateEmployee;

public sealed record UpdateEmployeeCommand(
    Guid EmployeeId,
    string FirstName,
    string LastName,
    Guid? DepartmentId,
    string? Email);

public interface IUpdateEmployee
{
    Task<IdentityResult> ExecuteAsync(UpdateEmployeeCommand command, CancellationToken cancellationToken);
}

public sealed class UpdateEmployeeHandler(
    IEmployeeStore employees,
    IEmployeeQueries employeeQueries,
    TimeProvider timeProvider) : IUpdateEmployee
{
    public async Task<IdentityResult> ExecuteAsync(UpdateEmployeeCommand command, CancellationToken cancellationToken)
    {
        var employee = await employees.GetByIdAsync(command.EmployeeId, cancellationToken);
        if (employee is null)
        {
            return IdentityResult.Failure(IdentityErrorCodes.NotFound, "Employee was not found.");
        }

        if (employee.Status is EmployeeStatus.Disabled or EmployeeStatus.Offboarded)
        {
            return IdentityResult.Failure(IdentityErrorCodes.Disabled, "The employee account cannot be updated.");
        }

        if (string.IsNullOrWhiteSpace(command.FirstName) || string.IsNullOrWhiteSpace(command.LastName))
        {
            return IdentityResult.Failure(IdentityErrorCodes.InvalidRequest, "First name and last name are required.");
        }

        var now = timeProvider.GetUtcNow();
        employee.FirstName = command.FirstName.Trim();
        employee.LastName = command.LastName.Trim();
        employee.DepartmentId = command.DepartmentId;

        if (!string.IsNullOrWhiteSpace(command.Email))
        {
            var normalizedEmail = IdentityEmail.Normalize(command.Email);
            if (!string.Equals(employee.NormalizedEmail, normalizedEmail, StringComparison.Ordinal))
            {
                var existing = await employeeQueries.GetByNormalizedEmailAsync(normalizedEmail, cancellationToken);
                if (existing is not null && existing.Id != employee.Id)
                {
                    return IdentityResult.Failure(IdentityErrorCodes.Conflict, "An employee with that email already exists.");
                }

                employee.Email = command.Email.Trim().ToLowerInvariant();
                employee.NormalizedEmail = normalizedEmail;
                employee.AuthenticationVersion++;
            }
        }

        employee.UpdatedAt = now;
        await employees.SaveChangesAsync(cancellationToken);
        return IdentityResult.Success();
    }
}
