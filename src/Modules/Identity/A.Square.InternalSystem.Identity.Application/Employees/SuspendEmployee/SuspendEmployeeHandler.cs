using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.Employees;

namespace A.Square.InternalSystem.Identity.Application.Employees.SuspendEmployee;

public sealed record SuspendEmployeeCommand(Guid EmployeeId);

public interface ISuspendEmployee
{
    Task<IdentityResult> ExecuteAsync(SuspendEmployeeCommand command, CancellationToken cancellationToken);
}

public sealed class SuspendEmployeeHandler(
    IEmployeeStore employees,
    IEmployeeSessionStore sessions,
    TimeProvider timeProvider) : ISuspendEmployee
{
    public async Task<IdentityResult> ExecuteAsync(SuspendEmployeeCommand command, CancellationToken cancellationToken)
    {
        var employee = await employees.GetByIdAsync(command.EmployeeId, cancellationToken);
        if (employee is null)
        {
            return IdentityResult.Failure(IdentityErrorCodes.NotFound, "Employee was not found.");
        }

        if (employee.Status != EmployeeStatus.Active)
        {
            return IdentityResult.Failure(IdentityErrorCodes.InvalidRequest, "Only an active employee can be suspended.");
        }

        var now = timeProvider.GetUtcNow();
        employee.Status = EmployeeStatus.Suspended;
        employee.AuthenticationVersion++;
        employee.UpdatedAt = now;
        await RevokeActiveSessions.ExecuteAsync(sessions, employee.Id, now, cancellationToken);
        await employees.SaveChangesAsync(cancellationToken);
        return IdentityResult.Success();
    }
}
