using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Organization.Domain;

namespace A.Square.InternalSystem.Identity.Application.Passwords.ResetPassword;

public sealed record ResetPasswordCommand(string PasswordResetProof, string NewPassword);

public interface IResetPassword
{
    Task<IdentityResult> ExecuteAsync(ResetPasswordCommand command, CancellationToken cancellationToken);
}

public sealed class ResetPasswordHandler(
    IEmployeeDirectory employees,
    IEmployeeCredentialStore credentials,
    IEmployeeSessionStore sessions,
    IPasswordResetTokenStore resets,
    IIdentityUnitOfWork unitOfWork,
    IPasswordHasher passwordHasher,
    ISignedProofValidator proofValidator,
    IIdentityAuditWriter audit,
    IIdentityTransaction transactions,
    TimeProvider timeProvider) : IResetPassword
{
    public async Task<IdentityResult> ExecuteAsync(
        ResetPasswordCommand command,
        CancellationToken cancellationToken)
    {
        if (!IdentityPasswordRules.IsValid(command.NewPassword))
        {
            return IdentityResult.Failure(IdentityErrorCodes.InvalidRequest, IdentityPasswordRules.FailureMessage);
        }

        var now = timeProvider.GetUtcNow();
        var proof = proofValidator.ValidatePasswordReset(command.PasswordResetProof, now);
        if (!proof.Succeeded || proof.Value is null || proof.Value.PasswordResetId is null)
        {
            return PasswordResetErrors.Invalid();
        }

        try
        {
            return await transactions.ExecuteAsync(async ct =>
            {
                var reset = await resets.GetByIdAsync(proof.Value.PasswordResetId.Value, ct);
                if (reset is null
                    || reset.EmployeeId != proof.Value.EmployeeId
                    || reset.ConsumedAt is not null
                    || reset.ExpiresAt <= now)
                {
                    return (false, PasswordResetErrors.Invalid());
                }

                var employee = await employees.GetByIdAsync(reset.EmployeeId, ct);
                if (employee is null || employee.Status != EmploymentStatus.Active)
                {
                    return (false, PasswordResetErrors.Invalid());
                }

                var credential = await credentials.GetActiveByEmployeeIdAsync(employee.EmployeeId, ct);
                if (credential is null)
                {
                    return (false, PasswordResetErrors.Invalid());
                }

                var consumed = await resets.ConsumeIfActiveAsync(reset.Id, now, ct);
                if (consumed != 1)
                {
                    return (false, PasswordResetErrors.Invalid());
                }

                // A reset proves control of the work mailbox, so it also clears failed-attempt lockout. It does
                // not lift an administrative suspension.
                credential.PasswordHash = passwordHasher.Hash(command.NewPassword);
                credential.AuthenticationVersion++;
                IdentityLockoutPolicy.ClearFailures(credential, now);
                await RevokeActiveSessions.ExecuteAsync(sessions, employee.EmployeeId, now, ct);
                await audit.RecordAsync(
                    new IdentityAuditEvent(
                        employee.EmployeeId,
                        IdentityAuditCodes.PasswordReset,
                        Denied: false,
                        AuthenticationVersion: credential.AuthenticationVersion),
                    ct);
                await unitOfWork.SaveChangesAsync(ct);
                return (true, IdentityResult.Success());
            }, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            return PasswordResetErrors.Invalid();
        }
    }
}
