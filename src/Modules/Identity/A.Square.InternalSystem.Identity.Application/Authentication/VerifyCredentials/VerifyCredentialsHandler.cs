using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.Credentials;
using A.Square.InternalSystem.Organization.Domain;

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
    IEmployeeDirectory employees,
    IEmployeeCredentialStore credentials,
    IIdentityUnitOfWork unitOfWork,
    IPasswordHasher passwordHasher,
    IMfaPendingProofIssuer mfaPendingProofIssuer,
    IIdentityAuditWriter audit,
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
        var employee = await employees.GetByNormalizedEmailAsync(
            IdentityEmail.Normalize(command.Email),
            cancellationToken);
        if (employee is null)
        {
            return IdentityResult<VerifyCredentialsResult>.Failure(
                IdentityErrorCodes.InvalidCredentials,
                "Email or password is incorrect.");
        }

        var credential = await credentials.GetActiveByEmployeeIdAsync(employee.EmployeeId, cancellationToken);
        var blocked = AccountGate.Evaluate(employee, credential, now);
        if (blocked is not null)
        {
            return IdentityResult<VerifyCredentialsResult>.Failure(blocked.Code, blocked.Message);
        }

        if (credential is null || !passwordHasher.Verify(command.Password, credential.PasswordHash))
        {
            if (credential is not null)
            {
                await AccountSecurityAudit.RecordFailedAttemptAsync(
                    credential, employee.EmployeeId, now, audit, cancellationToken);
                await unitOfWork.SaveChangesAsync(cancellationToken);
            }

            return IdentityResult<VerifyCredentialsResult>.Failure(
                IdentityErrorCodes.InvalidCredentials,
                "Email or password is incorrect.");
        }

        IdentityLockoutPolicy.ClearFailures(credential, now);
        var proof = await mfaPendingProofIssuer.IssueAsync(employee.EmployeeId, now, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return IdentityResult<VerifyCredentialsResult>.Success(
            new VerifyCredentialsResult(employee.EmployeeId, proof));
    }
}

/// <summary>
/// Whether an account may authenticate: the employee must be Active in Organization, and the credential must
/// not be suspended or locked (D-028: Suspended and Locked are credential state, not employee status).
/// </summary>
internal static class AccountGate
{
    public static IdentityError? Evaluate(
        EmployeeIdentityView employee,
        EmployeeCredential? credential,
        DateTimeOffset now)
    {
        return employee.Status switch
        {
            EmploymentStatus.PendingOnboarding =>
                new IdentityError(IdentityErrorCodes.Pending, "The account has not been activated."),
            EmploymentStatus.Deactivated =>
                new IdentityError(IdentityErrorCodes.Disabled, "The account is disabled."),
            _ when credential is null => null,
            _ when credential.IsSuspended =>
                new IdentityError(IdentityErrorCodes.Suspended, "The account is suspended."),
            _ when credential.IsLocked =>
                new IdentityError(IdentityErrorCodes.Locked, "The account is locked."),
            _ when IdentityLockoutPolicy.IsTemporarilyLockedOut(credential, now) =>
                new IdentityError(IdentityErrorCodes.Locked, "The account is temporarily locked."),
            _ => null,
        };
    }
}

internal static class AccountSecurityAudit
{
    /// <summary>Counts a failed attempt and audits it, plus the lockout when the attempt escalated it.</summary>
    public static async Task RecordFailedAttemptAsync(
        EmployeeCredential credential,
        Guid employeeId,
        DateTimeOffset now,
        IIdentityAuditWriter audit,
        CancellationToken cancellationToken)
    {
        var lockedOut = IdentityLockoutPolicy.RecordFailedAttempt(credential, now);
        await audit.RecordAsync(
            new IdentityAuditEvent(employeeId, IdentityAuditCodes.SignInFailed, Denied: true),
            cancellationToken);
        if (lockedOut)
        {
            await audit.RecordAsync(
                new IdentityAuditEvent(
                    employeeId,
                    IdentityAuditCodes.AccountLockedOut,
                    Denied: false,
                    LockoutLevel: credential.LockoutLevel),
                cancellationToken);
        }
    }
}
