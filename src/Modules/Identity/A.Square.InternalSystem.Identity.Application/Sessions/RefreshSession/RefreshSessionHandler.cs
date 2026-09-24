using A.Square.InternalSystem.Identity.Application.Ports;

namespace A.Square.InternalSystem.Identity.Application.Sessions.RefreshSession;

public sealed record RefreshSessionCommand(string RefreshToken);

public sealed record RefreshSessionResult(Guid SessionId, string RefreshToken);

public interface IRefreshSession
{
    Task<IdentityResult<RefreshSessionResult>> ExecuteAsync(
        RefreshSessionCommand command,
        CancellationToken cancellationToken);
}

public sealed class RefreshSessionHandler(
    IEmployeeCredentialStore credentials,
    IEmployeeSessionStore sessions,
    IIdentityUnitOfWork unitOfWork,
    ISessionTokenProvider sessionTokens,
    TimeProvider timeProvider) : IRefreshSession
{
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
        var current = await sessions.GetActiveByRefreshHashAsync(
            sessionTokens.Hash(command.RefreshToken),
            cancellationToken);
        if (current is null || current.ExpiresAt <= now)
        {
            return IdentityResult<RefreshSessionResult>.Failure(
                IdentityErrorCodes.Expired,
                "The session is invalid or expired.");
        }

        var credential = await credentials.GetActiveByEmployeeIdAsync(current.EmployeeId, cancellationToken);
        if (credential is null)
        {
            return IdentityResult<RefreshSessionResult>.Failure(IdentityErrorCodes.NotFound, "Employee was not found.");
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
        var replacement = SessionFactory.Create(current.EmployeeId, credential.AuthenticationVersion, issued.TokenHash, now);
        current.RevokedAt = now;
        current.ReplacedBySessionId = replacement.Id;
        await sessions.AddAsync(replacement, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return IdentityResult<RefreshSessionResult>.Success(new RefreshSessionResult(replacement.Id, issued.Token));
    }
}
