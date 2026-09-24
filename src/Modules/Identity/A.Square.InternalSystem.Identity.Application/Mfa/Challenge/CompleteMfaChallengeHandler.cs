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
    IEmployeeStore employees,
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
        var proof = proofs.Validate(command.MfaPendingProof, now);
        if (!proof.Succeeded || proof.Value is null)
        {
            return IdentityResult<CompleteMfaChallengeResult>.Failure(
                proof.Error!.Code,
                proof.Error.Message);
        }

        var employee = await employees.GetByIdAsync(proof.Value.EmployeeId, cancellationToken);
        if (employee is null)
        {
            return IdentityResult<CompleteMfaChallengeResult>.Failure(
                IdentityErrorCodes.Unauthorized,
                "The MFA pending proof is invalid.");
        }

        var blocked = AccountGate.Evaluate(employee, now);
        if (blocked is not null)
        {
            return IdentityResult<CompleteMfaChallengeResult>.Failure(blocked.Code, blocked.Message);
        }

        if (IdentityLockoutPolicy.IsTemporarilyLockedOut(employee, now))
        {
            return IdentityResult<CompleteMfaChallengeResult>.Failure(
                IdentityErrorCodes.Locked,
                "The account is temporarily locked.");
        }

        var method = await mfa.GetVerifiedMethodAsync(employee.Id, cancellationToken);
        var unusedCodes = await mfa.ListUnusedRecoveryCodesAsync(employee.Id, cancellationToken);
        var totpValid = method is not null && totp.Verify(protector.Unprotect(method.ProtectedSecret), command.Code, now);
        var matchingRecovery = unusedCodes.FirstOrDefault(code =>
            string.Equals(code.CodeHash, tokens.Hash(command.Code.Trim().ToUpperInvariant()), StringComparison.Ordinal));

        if (!totpValid && matchingRecovery is null)
        {
            IdentityLockoutPolicy.RecordFailedPasswordAttempt(employee, now);
            await employees.SaveChangesAsync(cancellationToken);
            return IdentityResult<CompleteMfaChallengeResult>.Failure(
                IdentityErrorCodes.MfaFailed,
                "The MFA code is incorrect.");
        }

        if (matchingRecovery is not null)
        {
            matchingRecovery.UsedAt = now;
        }

        IdentityLockoutPolicy.ClearFailures(employee, now);
        var issued = sessionTokens.Create();
        var session = SessionFactory.Create(employee.Id, employee.AuthenticationVersion, issued.TokenHash, now);
        employee.LastLoginAt = now;
        employee.UpdatedAt = now;
        await sessions.AddAsync(session, cancellationToken);
        await employees.SaveChangesAsync(cancellationToken);
        return IdentityResult<CompleteMfaChallengeResult>.Success(
            new CompleteMfaChallengeResult(
                employee.Id,
                session.Id,
                issued.Token,
                accessTokens.Issue(employee.Id, now)));
    }
}
