using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.Employees;

namespace A.Square.InternalSystem.Identity.Application.Mfa.DisableMfa;

public sealed record DisableMfaCommand(Guid EmployeeId, string Password);

public interface IDisableMfa
{
    Task<IdentityResult> ExecuteAsync(DisableMfaCommand command, CancellationToken cancellationToken);
}

public sealed class DisableMfaHandler(
    IEmployeeStore employees,
    IEmployeeCredentialStore credentials,
    IEmployeeSessionStore sessions,
    IMfaStore mfa,
    IPasswordHasher passwordHasher,
    TimeProvider timeProvider) : IDisableMfa
{
    public async Task<IdentityResult> ExecuteAsync(DisableMfaCommand command, CancellationToken cancellationToken)
    {
        var employee = await employees.GetByIdAsync(command.EmployeeId, cancellationToken);
        if (employee is null)
        {
            return IdentityResult.Failure(IdentityErrorCodes.NotFound, "Employee was not found.");
        }

        if (employee.Status != EmployeeStatus.Active)
        {
            return IdentityResult.Failure(IdentityErrorCodes.InvalidRequest, "Only an active employee can disable MFA.");
        }

        var credential = await credentials.GetActiveByEmployeeIdAsync(employee.Id, cancellationToken);
        if (credential is null || !passwordHasher.Verify(command.Password, credential.PasswordHash))
        {
            return IdentityResult.Failure(IdentityErrorCodes.InvalidCredentials, "The password is incorrect.");
        }

        var now = timeProvider.GetUtcNow();
        await mfa.DisableMethodsAsync(employee.Id, now, cancellationToken);
        await mfa.InvalidateUnusedRecoveryCodesAsync(employee.Id, now, cancellationToken);
        employee.MfaEnabled = false;
        employee.AuthenticationVersion++;
        employee.UpdatedAt = now;
        await RevokeActiveSessions.ExecuteAsync(sessions, employee.Id, now, cancellationToken);
        await employees.SaveChangesAsync(cancellationToken);
        return IdentityResult.Success();
    }
}
