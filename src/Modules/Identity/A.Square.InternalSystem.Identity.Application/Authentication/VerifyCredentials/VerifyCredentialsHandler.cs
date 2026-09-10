using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.Employees;

namespace A.Square.InternalSystem.Identity.Application.Authentication.VerifyCredentials;

public sealed record VerifyCredentialsCommand(string Email, string Password);

public sealed record VerifyCredentialsResult(Guid EmployeeId, string MfaPendingProof);

public interface IVerifyCredentials
{
    Task<IdentityResult<VerifyCredentialsResult>> ExecuteAsync(
        VerifyCredentialsCommand command,
        CancellationToken cancellationToken);
}

public sealed class VerifyCredentialsHandler(
    IEmployeeQueries employeeQueries,
    IEmployeeStore employees,
    IEmployeeCredentialStore credentials,
    IPasswordHasher passwordHasher,
    IMfaPendingProofIssuer mfaPendingProofIssuer,
    TimeProvider timeProvider) : IVerifyCredentials
{
    public async Task<IdentityResult<VerifyCredentialsResult>> ExecuteAsync(
        VerifyCredentialsCommand command,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(command.Email) || string.IsNullOrWhiteSpace(command.Password))
        {
            return IdentityResult<VerifyCredentialsResult>.Failure(
                IdentityErrorCodes.InvalidCredentials,
                "Email and password are required.");
        }

        var now = timeProvider.GetUtcNow();
        var employee = await employeeQueries.GetByNormalizedEmailAsync(
            IdentityEmail.Normalize(command.Email),
            cancellationToken);
        if (employee is null)
        {
            return IdentityResult<VerifyCredentialsResult>.Failure(
                IdentityErrorCodes.InvalidCredentials,
                "Email or password is incorrect.");
        }

        var blocked = AccountGate.Evaluate(employee, now);
        if (blocked is not null)
        {
            return IdentityResult<VerifyCredentialsResult>.Failure(blocked.Code, blocked.Message);
        }

        if (IdentityLockoutPolicy.IsTemporarilyLockedOut(employee, now))
        {
            return IdentityResult<VerifyCredentialsResult>.Failure(
                IdentityErrorCodes.Locked,
                "The account is temporarily locked.");
        }

        var credential = await credentials.GetActiveByEmployeeIdAsync(employee.Id, cancellationToken);
        if (credential is null || !passwordHasher.Verify(command.Password, credential.PasswordHash))
        {
            IdentityLockoutPolicy.RecordFailedPasswordAttempt(employee, now);
            await employees.SaveChangesAsync(cancellationToken);
            return IdentityResult<VerifyCredentialsResult>.Failure(
                IdentityErrorCodes.InvalidCredentials,
                "Email or password is incorrect.");
        }

        IdentityLockoutPolicy.ClearFailures(employee, now);
        await employees.SaveChangesAsync(cancellationToken);
        var proof = mfaPendingProofIssuer.Issue(employee.Id, now);
        return IdentityResult<VerifyCredentialsResult>.Success(
            new VerifyCredentialsResult(employee.Id, proof));
    }
}

internal static class AccountGate
{
    public static IdentityError? Evaluate(Employee employee, DateTimeOffset now)
    {
        return employee.Status switch
        {
            EmployeeStatus.Pending => new IdentityError(IdentityErrorCodes.Pending, "The account has not been activated."),
            EmployeeStatus.Suspended => new IdentityError(IdentityErrorCodes.Suspended, "The account is suspended."),
            EmployeeStatus.Locked => new IdentityError(IdentityErrorCodes.Locked, "The account is locked."),
            EmployeeStatus.Disabled => new IdentityError(IdentityErrorCodes.Disabled, "The account is disabled."),
            EmployeeStatus.Offboarded => new IdentityError(IdentityErrorCodes.Offboarded, "The account has been offboarded."),
            EmployeeStatus.Active when IdentityLockoutPolicy.IsTemporarilyLockedOut(employee, now) =>
                new IdentityError(IdentityErrorCodes.Locked, "The account is temporarily locked."),
            _ => null,
        };
    }
}
