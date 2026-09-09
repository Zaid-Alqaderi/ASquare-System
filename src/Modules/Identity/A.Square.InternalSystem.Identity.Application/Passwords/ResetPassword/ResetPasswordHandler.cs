using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.Employees;

namespace A.Square.InternalSystem.Identity.Application.Passwords.ResetPassword;

public sealed record ResetPasswordCommand(string Token, string NewPassword);

public interface IResetPassword
{
    Task<IdentityResult> ExecuteAsync(ResetPasswordCommand command, CancellationToken cancellationToken);
}

public sealed class ResetPasswordHandler(
    IEmployeeStore employees,
    IEmployeeCredentialStore credentials,
    IEmployeeSessionStore sessions,
    IPasswordResetTokenStore resets,
    IPasswordHasher passwordHasher,
    ISecureTokenGenerator tokens,
    TimeProvider timeProvider) : IResetPassword
{
    public async Task<IdentityResult> ExecuteAsync(
        ResetPasswordCommand command,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(command.NewPassword) || command.NewPassword.Length < 12)
        {
            return IdentityResult.Failure(IdentityErrorCodes.InvalidRequest, "Password must be at least 12 characters.");
        }

        var now = timeProvider.GetUtcNow();
        var reset = await resets.GetActiveByTokenHashAsync(tokens.Hash(command.Token), now, cancellationToken);
        if (reset is null)
        {
            return IdentityResult.Failure(IdentityErrorCodes.Expired, "The reset token is invalid or expired.");
        }

        var employee = await employees.GetByIdAsync(reset.EmployeeId, cancellationToken);
        if (employee is null)
        {
            return IdentityResult.Failure(IdentityErrorCodes.NotFound, "Employee was not found.");
        }

        if (employee.Status is EmployeeStatus.Pending or EmployeeStatus.Disabled or EmployeeStatus.Offboarded)
        {
            return IdentityResult.Failure(IdentityErrorCodes.InvalidRequest, "Password recovery is not valid for this account.");
        }

        var credential = await credentials.GetActiveByEmployeeIdAsync(employee.Id, cancellationToken);
        if (credential is null)
        {
            return IdentityResult.Failure(IdentityErrorCodes.InvalidRequest, "The employee does not have an active credential.");
        }

        reset.ConsumedAt = now;
        credential.PasswordHash = passwordHasher.Hash(command.NewPassword);
        credential.UpdatedAt = now;
        employee.Status = EmployeeStatus.Active;
        employee.AuthenticationVersion++;
        IdentityLockoutPolicy.ClearFailures(employee, now);
        await RevokeActiveSessions.ExecuteAsync(sessions, employee.Id, now, cancellationToken);
        await employees.SaveChangesAsync(cancellationToken);
        return IdentityResult.Success();
    }
}
