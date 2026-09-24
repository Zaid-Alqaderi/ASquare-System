using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.Employees;

namespace A.Square.InternalSystem.Identity.Application.Employees.OffboardEmployee;

public sealed record OffboardEmployeeCommand(Guid EmployeeId);

public interface IOffboardEmployee
{
    Task<IdentityResult> ExecuteAsync(OffboardEmployeeCommand command, CancellationToken cancellationToken);
}

public sealed class OffboardEmployeeHandler(
    IEmployeeStore employees,
    IEmployeeCredentialStore credentials,
    IEmployeeSessionStore sessions,
    IMfaStore mfa,
    TimeProvider timeProvider) : IOffboardEmployee
{
    public async Task<IdentityResult> ExecuteAsync(OffboardEmployeeCommand command, CancellationToken cancellationToken)
    {
        var employee = await employees.GetByIdAsync(command.EmployeeId, cancellationToken);
        if (employee is null)
        {
            return IdentityResult.Failure(IdentityErrorCodes.NotFound, "Employee was not found.");
        }

        if (employee.Status == EmployeeStatus.Offboarded)
        {
            return IdentityResult.Success();
        }

        var now = timeProvider.GetUtcNow();
        employee.Status = EmployeeStatus.Offboarded;
        employee.OffboardedAt = now;
        employee.MfaEnabled = false;
        employee.AuthenticationVersion++;
        IdentityLockoutPolicy.ClearFailures(employee, now);

        var credential = await credentials.GetActiveByEmployeeIdAsync(employee.Id, cancellationToken);
        if (credential is not null)
        {
            credential.RevokedAt = now;
            credential.UpdatedAt = now;
        }

        await mfa.DisableMethodsAsync(employee.Id, now, cancellationToken);
        await mfa.InvalidateUnusedRecoveryCodesAsync(employee.Id, now, cancellationToken);
        await RevokeActiveSessions.ExecuteAsync(sessions, employee.Id, now, cancellationToken);
        await employees.SaveChangesAsync(cancellationToken);
        return IdentityResult.Success();
    }
}
