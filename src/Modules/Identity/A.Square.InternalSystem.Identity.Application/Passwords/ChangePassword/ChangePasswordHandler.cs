using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Organization.Domain;

namespace A.Square.InternalSystem.Identity.Application.Passwords.ChangePassword;

public sealed record ChangePasswordCommand(Guid EmployeeId, string CurrentPassword, string NewPassword);

public interface IChangePassword
{
    Task<IdentityResult> ExecuteAsync(ChangePasswordCommand command, CancellationToken cancellationToken);
}

public sealed class ChangePasswordHandler(
    IEmployeeDirectory employees,
    IEmployeeCredentialStore credentials,
    IEmployeeSessionStore sessions,
    IIdentityUnitOfWork unitOfWork,
    IPasswordHasher passwordHasher,
    IIdentityAuditWriter audit,
    TimeProvider timeProvider) : IChangePassword
{
    public async Task<IdentityResult> ExecuteAsync(
        ChangePasswordCommand command,
        CancellationToken cancellationToken)
    {
        if (!IdentityPasswordRules.IsValid(command.NewPassword))
        {
            return IdentityResult.Failure(IdentityErrorCodes.InvalidRequest, IdentityPasswordRules.FailureMessage);
        }

        var employee = await employees.GetByIdAsync(command.EmployeeId, cancellationToken);
        if (employee is null)
        {
            return IdentityResult.Failure(IdentityErrorCodes.NotFound, "Employee was not found.");
        }

        if (employee.Status != EmploymentStatus.Active)
        {
            return IdentityResult.Failure(IdentityErrorCodes.InvalidRequest, "Only an active employee can change a password.");
        }

        var credential = await credentials.GetActiveByEmployeeIdAsync(employee.EmployeeId, cancellationToken);
        if (credential is null || !passwordHasher.Verify(command.CurrentPassword, credential.PasswordHash))
        {
            return IdentityResult.Failure(IdentityErrorCodes.InvalidCredentials, "The current password is incorrect.");
        }

        var now = timeProvider.GetUtcNow();
        credential.PasswordHash = passwordHasher.Hash(command.NewPassword);
        credential.AuthenticationVersion++;
        credential.UpdatedAt = now;
        await RevokeActiveSessions.ExecuteAsync(sessions, employee.EmployeeId, now, cancellationToken);
        await audit.RecordAsync(
            new IdentityAuditEvent(
                employee.EmployeeId,
                IdentityAuditCodes.PasswordChanged,
                Denied: false,
                AuthenticationVersion: credential.AuthenticationVersion),
            cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return IdentityResult.Success();
    }
}
