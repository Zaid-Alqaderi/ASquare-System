using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.Mfa;

namespace A.Square.InternalSystem.Identity.Application.Mfa.Challenge;

public sealed record CompleteMfaChallengeCommand(Guid ChallengeId, string Code);

public sealed record CompleteMfaChallengeResult(Guid EmployeeId, Guid SessionId, string RefreshToken);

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
    TimeProvider timeProvider) : ICompleteMfaChallenge
{
    public async Task<IdentityResult<CompleteMfaChallengeResult>> ExecuteAsync(
        CompleteMfaChallengeCommand command,
        CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var challenge = await mfa.GetChallengeByIdAsync(command.ChallengeId, cancellationToken);
        if (challenge is null ||
            challenge.Purpose != MfaChallengePurpose.Authentication ||
            challenge.CompletedAt is not null ||
            challenge.ExpiresAt <= now ||
            challenge.FailedAttemptCount >= 5)
        {
            return IdentityResult<CompleteMfaChallengeResult>.Failure(
                IdentityErrorCodes.Expired,
                "The MFA challenge is invalid or expired.");
        }

        var employee = await employees.GetByIdAsync(challenge.EmployeeId, cancellationToken);
        if (employee is null)
        {
            return IdentityResult<CompleteMfaChallengeResult>.Failure(IdentityErrorCodes.NotFound, "Employee was not found.");
        }

        var method = await mfa.GetVerifiedMethodAsync(employee.Id, cancellationToken);
        var unusedCodes = await mfa.ListUnusedRecoveryCodesAsync(employee.Id, cancellationToken);
        var totpValid = method is not null && totp.Verify(protector.Unprotect(method.ProtectedSecret), command.Code, now);
        var matchingRecovery = unusedCodes.FirstOrDefault(code =>
            string.Equals(code.CodeHash, tokens.Hash(command.Code.Trim().ToUpperInvariant()), StringComparison.Ordinal));

        if (!totpValid && matchingRecovery is null)
        {
            challenge.FailedAttemptCount++;
            await employees.SaveChangesAsync(cancellationToken);
            return IdentityResult<CompleteMfaChallengeResult>.Failure(
                IdentityErrorCodes.MfaFailed,
                "The MFA code is incorrect.");
        }

        if (matchingRecovery is not null)
        {
            matchingRecovery.UsedAt = now;
        }

        challenge.CompletedAt = now;
        var issued = sessionTokens.Create();
        var session = SessionFactory.Create(employee.Id, employee.AuthenticationVersion, issued.TokenHash, now);
        employee.LastLoginAt = now;
        employee.UpdatedAt = now;
        await sessions.AddAsync(session, cancellationToken);
        await employees.SaveChangesAsync(cancellationToken);
        return IdentityResult<CompleteMfaChallengeResult>.Success(
            new CompleteMfaChallengeResult(employee.Id, session.Id, issued.Token));
    }
}
