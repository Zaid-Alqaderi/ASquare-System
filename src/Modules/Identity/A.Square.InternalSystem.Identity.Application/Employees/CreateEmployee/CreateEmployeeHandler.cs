using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.Employees;

namespace A.Square.InternalSystem.Identity.Application.Employees.CreateEmployee;

public sealed record CreateEmployeeCommand(string Email, string FirstName, string LastName, Guid? DepartmentId);

public sealed record CreateEmployeeResult(Guid EmployeeId, string Email, EmployeeStatus Status);

public interface ICreateEmployee
{
    Task<IdentityResult<CreateEmployeeResult>> ExecuteAsync(CreateEmployeeCommand command, CancellationToken cancellationToken);
}

public sealed class CreateEmployeeHandler(
    IEmployeeStore employees,
    IEmployeeQueries employeeQueries,
    TimeProvider timeProvider) : ICreateEmployee
{
    public async Task<IdentityResult<CreateEmployeeResult>> ExecuteAsync(
        CreateEmployeeCommand command,
        CancellationToken cancellationToken)
    {
        if (!IdentityEmail.IsWorkEmail(command.Email)
            || !IdentityPersonName.IsValid(command.FirstName)
            || !IdentityPersonName.IsValid(command.LastName))
        {
            var message = !IdentityEmail.IsWorkEmail(command.Email)
                ? IdentityEmail.InvalidWorkEmailMessage
                : IdentityPersonName.FailureMessage;
            return IdentityResult<CreateEmployeeResult>.Failure(IdentityErrorCodes.InvalidRequest, message);
        }

        var departmentId = command.DepartmentId is null || command.DepartmentId == Guid.Empty
            ? null
            : command.DepartmentId;
        if (!IdentityKnownDepartments.IsAllowed(departmentId))
        {
            return IdentityResult<CreateEmployeeResult>.Failure(
                IdentityErrorCodes.InvalidRequest,
                IdentityKnownDepartments.InvalidDepartmentMessage);
        }

        var normalizedEmail = IdentityEmail.Normalize(command.Email);
        if (await employeeQueries.GetByNormalizedEmailAsync(normalizedEmail, cancellationToken) is not null)
        {
            return IdentityResult<CreateEmployeeResult>.Failure(
                IdentityErrorCodes.Conflict,
                "An employee with that email already exists.");
        }

        var now = timeProvider.GetUtcNow();
        var employee = new Employee
        {
            Id = Guid.NewGuid(),
            Email = command.Email.Trim().ToLowerInvariant(),
            NormalizedEmail = normalizedEmail,
            FirstName = command.FirstName.Trim(),
            LastName = command.LastName.Trim(),
            Status = EmployeeStatus.Pending,
            DepartmentId = departmentId,
            AuthenticationVersion = 1,
            CreatedAt = now,
            UpdatedAt = now,
        };

        await employees.AddAsync(employee, cancellationToken);
        await employees.SaveChangesAsync(cancellationToken);
        return IdentityResult<CreateEmployeeResult>.Success(
            new CreateEmployeeResult(employee.Id, employee.Email, employee.Status));
    }
}
