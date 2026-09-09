using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.Employees;

namespace A.Square.InternalSystem.Identity.Application.Passwords.ChangePassword;

public sealed record ChangePasswordCommand(Guid EmployeeId, string CurrentPassword, string NewPassword);

public interface IChangePassword
{
    Task<IdentityResult> ExecuteAsync(ChangePasswordCommand command, CancellationToken cancellationToken);
}

public sealed class ChangePasswordHandler(
    IEmployeeStore employees,
    IEmployeeCredentialStore credentials,
    IEmployeeSessionStore sessions,
    IPasswordHasher passwordHasher,
    TimeProvider timeProvider) : IChangePassword
{
    public async Task<IdentityResult> ExecuteAsync(
        ChangePasswordCommand command,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(command.NewPassword) || command.NewPassword.Length < 12)
        {
            return IdentityResult.Failure(IdentityErrorCodes.InvalidRequest, "Password must be at least 12 characters.");
        }

        var employee = await employees.GetByIdAsync(command.EmployeeId, cancellationToken);
        if (employee is null)
        {
            return IdentityResult.Failure(IdentityErrorCodes.NotFound, "Employee was not found.");
        }

        if (employee.Status != EmployeeStatus.Active)
        {
            return IdentityResult.Failure(IdentityErrorCodes.InvalidRequest, "Only an active employee can change a password.");
        }

        var credential = await credentials.GetActiveByEmployeeIdAsync(employee.Id, cancellationToken);
        if (credential is null || !passwordHasher.Verify(command.CurrentPassword, credential.PasswordHash))
        {
            return IdentityResult.Failure(IdentityErrorCodes.InvalidCredentials, "The current password is incorrect.");
        }

        var now = timeProvider.GetUtcNow();
        credential.PasswordHash = passwordHasher.Hash(command.NewPassword);
        credential.UpdatedAt = now;
        employee.AuthenticationVersion++;
        employee.UpdatedAt = now;
        await RevokeActiveSessions.ExecuteAsync(sessions, employee.Id, now, cancellationToken);
        await employees.SaveChangesAsync(cancellationToken);
        return IdentityResult.Success();
    }
}
