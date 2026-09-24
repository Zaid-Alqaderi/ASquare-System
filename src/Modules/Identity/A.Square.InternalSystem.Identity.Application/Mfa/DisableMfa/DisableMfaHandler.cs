using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Organization.Domain;

namespace A.Square.InternalSystem.Identity.Application.Mfa.DisableMfa;

public sealed record DisableMfaCommand(Guid EmployeeId, string Password);

public interface IDisableMfa
{
    Task<IdentityResult> ExecuteAsync(DisableMfaCommand command, CancellationToken cancellationToken);
}

public sealed class DisableMfaHandler(
    IEmployeeDirectory employees,
    IEmployeeCredentialStore credentials,
    IEmployeeSessionStore sessions,
    IIdentityUnitOfWork unitOfWork,
    IIdentityAuditWriter audit,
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

        if (employee.Status != EmploymentStatus.Active)
        {
            return IdentityResult.Failure(IdentityErrorCodes.InvalidRequest, "Only an active employee can disable MFA.");
        }

        var credential = await credentials.GetActiveByEmployeeIdAsync(employee.EmployeeId, cancellationToken);
        if (credential is null || !passwordHasher.Verify(command.Password, credential.PasswordHash))
        {
            return IdentityResult.Failure(IdentityErrorCodes.InvalidCredentials, "The password is incorrect.");
        }

        var now = timeProvider.GetUtcNow();
        await mfa.DisableMethodsAsync(employee.EmployeeId, now, cancellationToken);
        await mfa.InvalidateUnusedRecoveryCodesAsync(employee.EmployeeId, now, cancellationToken);
        credential.MfaEnabled = false;
        credential.AuthenticationVersion++;
        credential.UpdatedAt = now;
        await RevokeActiveSessions.ExecuteAsync(sessions, employee.EmployeeId, now, cancellationToken);
        await audit.RecordAsync(
            new IdentityAuditEvent(
                employee.EmployeeId,
                IdentityAuditCodes.MfaDisabled,
                Denied: false,
                AuthenticationVersion: credential.AuthenticationVersion),
            cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return IdentityResult.Success();
    }
}
