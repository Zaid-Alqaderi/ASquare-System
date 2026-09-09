using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.Employees;

namespace A.Square.InternalSystem.Identity.Application.Employees.ReactivateEmployee;

public sealed record ReactivateEmployeeCommand(Guid EmployeeId);

public interface IReactivateEmployee
{
    Task<IdentityResult> ExecuteAsync(ReactivateEmployeeCommand command, CancellationToken cancellationToken);
}

public sealed class ReactivateEmployeeHandler(
    IEmployeeStore employees,
    IEmployeeCredentialStore credentials,
    TimeProvider timeProvider) : IReactivateEmployee
{
    public async Task<IdentityResult> ExecuteAsync(ReactivateEmployeeCommand command, CancellationToken cancellationToken)
    {
        var employee = await employees.GetByIdAsync(command.EmployeeId, cancellationToken);
        if (employee is null)
        {
            return IdentityResult.Failure(IdentityErrorCodes.NotFound, "Employee was not found.");
        }

        if (employee.Status is not (EmployeeStatus.Suspended or EmployeeStatus.Disabled or EmployeeStatus.Locked))
        {
            return IdentityResult.Failure(IdentityErrorCodes.InvalidRequest, "The employee cannot be reactivated from the current status.");
        }

        var credential = await credentials.GetActiveByEmployeeIdAsync(employee.Id, cancellationToken);
        if (credential is null)
        {
            return IdentityResult.Failure(IdentityErrorCodes.InvalidRequest, "The employee does not have an active credential.");
        }

        var now = timeProvider.GetUtcNow();
        employee.Status = EmployeeStatus.Active;
        IdentityLockoutPolicy.ClearFailures(employee, now);
        employee.AuthenticationVersion++;
        employee.UpdatedAt = now;
        await employees.SaveChangesAsync(cancellationToken);
        return IdentityResult.Success();
    }
}
