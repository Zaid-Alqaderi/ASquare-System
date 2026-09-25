using A.Square.InternalSystem.Identity.Application.Authentication.VerifyCredentials;
using A.Square.InternalSystem.Identity.Application.Ports;

namespace A.Square.InternalSystem.Identity.Application.Sessions.RefreshSession;

public sealed record RefreshSessionCommand(string RefreshToken);

public sealed record RefreshSessionResult(Guid SessionId, string RefreshToken, string AccessToken);

public interface IRefreshSession
{
    Task<IdentityResult<RefreshSessionResult>> ExecuteAsync(
        RefreshSessionCommand command,
        CancellationToken cancellationToken);
}

/// <summary>
/// Rotates a refresh token (D-037). Every refresh revokes the presented session, links it to its replacement and
/// issues a new refresh token plus a new access token. Presenting a refresh token that was already rotated means it was
/// copied, so the whole family (the chain of replacements that descends from it) is revoked and the event is audited.
/// </summary>
public sealed class RefreshSessionHandler(
    IEmployeeDirectory employees,
    IEmployeeCredentialStore credentials,
    IEmployeeSessionStore sessions,
    IIdentityUnitOfWork unitOfWork,
    IIdentityAuditWriter audit,
    ISessionTokenProvider sessionTokens,
    IHumanAccessTokenIssuer accessTokens,
    TimeProvider timeProvider) : IRefreshSession
{
    // A family is a chain of one session per refresh; this only guards against a corrupted (cyclic) chain.
    private const int MaxFamilyLength = 10_000;

    public async Task<IdentityResult<RefreshSessionResult>> ExecuteAsync(
        RefreshSessionCommand command,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(command.RefreshToken))
        {
            return IdentityResult<RefreshSessionResult>.Failure(
                IdentityErrorCodes.InvalidRequest,
                "Refresh token is required.");
        }

        var now = timeProvider.GetUtcNow();
        var current = await sessions.GetByRefreshHashAsync(
            sessionTokens.Hash(command.RefreshToken),
            cancellationToken);
        if (current is null)
        {
            return IdentityResult<RefreshSessionResult>.Failure(
                IdentityErrorCodes.Expired,
                "The session is invalid or expired.");
        }

        if (current.RevokedAt is not null)
        {
            if (current.ReplacedBySessionId is null)
            {
                // Ended by logout, password change or an administrator: not a rotation, so nothing to detect.
                return IdentityResult<RefreshSessionResult>.Failure(
                    IdentityErrorCodes.Expired,
                    "The session is invalid or expired.");
            }

            return await RevokeFamilyAsync(current.EmployeeId, current.ReplacedBySessionId.Value, now, cancellationToken);
        }

        // The 14-day window rolls with every refresh, so the family also has an absolute lifetime that refreshing
        // cannot extend: past it the employee has to sign in again.
        if (current.ExpiresAt <= now || current.FamilyStartedAt.Add(IdentityDurations.AbsoluteSessionLifetime) <= now)
        {
            return IdentityResult<RefreshSessionResult>.Failure(
                IdentityErrorCodes.Expired,
                "The session is invalid or expired.");
        }

        var employee = await employees.GetByIdAsync(current.EmployeeId, cancellationToken);
        var credential = await credentials.GetActiveByEmployeeIdAsync(current.EmployeeId, cancellationToken);
        if (employee is null || credential is null)
        {
            return IdentityResult<RefreshSessionResult>.Failure(IdentityErrorCodes.NotFound, "Employee was not found.");
        }

        var blocked = AccountGate.Evaluate(employee, credential, now);
        if (blocked is not null)
        {
            return IdentityResult<RefreshSessionResult>.Failure(blocked.Code, blocked.Message);
        }

        if (current.BoundAuthenticationVersion != credential.AuthenticationVersion)
        {
            current.RevokedAt = now;
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return IdentityResult<RefreshSessionResult>.Failure(
                IdentityErrorCodes.Revoked,
                "The session is no longer valid.");
        }

        var issued = sessionTokens.Create();
        var replacement = SessionFactory.Create(
            current.EmployeeId,
            credential.AuthenticationVersion,
            issued.TokenHash,
            now,
            current.FamilyStartedAt);
        current.RevokedAt = now;
        current.ReplacedBySessionId = replacement.Id;
        await sessions.AddAsync(replacement, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return IdentityResult<RefreshSessionResult>.Success(
            new RefreshSessionResult(replacement.Id, issued.Token, accessTokens.Issue(current.EmployeeId, now)));
    }

    private async Task<IdentityResult<RefreshSessionResult>> RevokeFamilyAsync(
        Guid employeeId,
        Guid firstReplacementId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        Guid? nextId = firstReplacementId;
        for (var hops = 0; nextId is not null && hops < MaxFamilyLength; hops++)
        {
            var member = await sessions.GetByIdAsync(nextId.Value, cancellationToken);
            if (member is null)
            {
                break;
            }

            member.RevokedAt ??= now;
            nextId = member.ReplacedBySessionId;
        }

        await audit.RecordAsync(
            new IdentityAuditEvent(employeeId, IdentityAuditCodes.SessionFamilyRevoked, Denied: false),
            cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return IdentityResult<RefreshSessionResult>.Failure(
            IdentityErrorCodes.Revoked,
            "The session is no longer valid.");
    }
}
