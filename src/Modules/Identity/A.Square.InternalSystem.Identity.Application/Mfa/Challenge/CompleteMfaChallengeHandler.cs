using A.Square.InternalSystem.Identity.Application.Authentication.VerifyCredentials;
using A.Square.InternalSystem.Identity.Application.Ports;

namespace A.Square.InternalSystem.Identity.Application.Mfa.Challenge;

public sealed record CompleteMfaChallengeCommand(string MfaPendingProof, string Code);

public sealed record CompleteMfaChallengeResult(
    Guid EmployeeId,
    Guid SessionId,
    string RefreshToken,
    string AccessToken);

public interface ICompleteMfaChallenge
{
    Task<IdentityResult<CompleteMfaChallengeResult>> ExecuteAsync(
        CompleteMfaChallengeCommand command,
        CancellationToken cancellationToken);
}

public sealed class CompleteMfaChallengeHandler(
    IEmployeeDirectory employees,
    IEmployeeCredentialStore credentials,
    IIdentityUnitOfWork unitOfWork,
    IIdentityAuditWriter audit,
    IEmployeeSessionStore sessions,
    IMfaStore mfa,
    ITotpProvider totp,
    IMfaSecretProtector protector,
    ISecureTokenGenerator tokens,
    ISessionTokenProvider sessionTokens,
    IMfaPendingProofValidator proofs,
    IHumanAccessTokenIssuer accessTokens,
    TimeProvider timeProvider) : ICompleteMfaChallenge
{
    public async Task<IdentityResult<CompleteMfaChallengeResult>> ExecuteAsync(
        CompleteMfaChallengeCommand command,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(command.Code))
        {
            return IdentityResult<CompleteMfaChallengeResult>.Failure(
                IdentityErrorCodes.InvalidRequest,
                "The MFA code is required.");
        }

        var now = timeProvider.GetUtcNow();
        var proof = await proofs.ValidateAsync(command.MfaPendingProof, now, cancellationToken);
        if (!proof.Succeeded || proof.Value is null)
        {
            return IdentityResult<CompleteMfaChallengeResult>.Failure(
                proof.Error!.Code,
                proof.Error.Message);
        }

        var employee = await employees.GetByIdAsync(proof.Value.EmployeeId, cancellationToken);
        var credential = await credentials.GetActiveByEmployeeIdAsync(proof.Value.EmployeeId, cancellationToken);
        if (employee is null || credential is null)
        {
            return IdentityResult<CompleteMfaChallengeResult>.Failure(
                IdentityErrorCodes.Unauthorized,
                "The MFA pending proof is invalid.");
        }

        var blocked = AccountGate.Evaluate(employee, credential, now);
        if (blocked is not null)
        {
            return IdentityResult<CompleteMfaChallengeResult>.Failure(blocked.Code, blocked.Message);
        }

        var method = await mfa.GetVerifiedMethodAsync(employee.EmployeeId, cancellationToken);
        var unusedCodes = await mfa.ListUnusedRecoveryCodesAsync(employee.EmployeeId, cancellationToken);
        var totpValid = method is not null && totp.Verify(protector.Unprotect(method.ProtectedSecret), command.Code, now);
        var matchingRecovery = unusedCodes.FirstOrDefault(code =>
            string.Equals(code.CodeHash, tokens.Hash(command.Code.Trim().ToUpperInvariant()), StringComparison.Ordinal));

        if (!totpValid && matchingRecovery is null)
        {
            await AccountSecurityAudit.RecordFailedAttemptAsync(
                credential, employee.EmployeeId, now, audit, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return IdentityResult<CompleteMfaChallengeResult>.Failure(
                IdentityErrorCodes.MfaFailed,
                "The MFA code is incorrect.");
        }

        if (matchingRecovery is not null)
        {
            matchingRecovery.UsedAt = now;
        }

        // Single use: consume the proof atomically before any session exists, so a replayed proof (or a concurrent
        // request carrying the same proof and code) cannot mint a second session.
        if (!await proofs.ConsumeAsync(proof.Value.ProofId, now, cancellationToken))
        {
            return IdentityResult<CompleteMfaChallengeResult>.Failure(
                IdentityErrorCodes.Unauthorized,
                "The MFA pending proof is invalid.");
        }

        IdentityLockoutPolicy.ClearFailures(credential, now);
        var issued = sessionTokens.Create();
        var session = SessionFactory.Create(employee.EmployeeId, credential.AuthenticationVersion, issued.TokenHash, now);
        credential.LastLoginAt = now;
        await sessions.AddAsync(session, cancellationToken);
        await audit.RecordAsync(
            new IdentityAuditEvent(employee.EmployeeId, IdentityAuditCodes.SignInSucceeded, Denied: false),
            cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return IdentityResult<CompleteMfaChallengeResult>.Success(
            new CompleteMfaChallengeResult(
                employee.EmployeeId,
                session.Id,
                issued.Token,
                accessTokens.Issue(employee.EmployeeId, now)));
    }
}
