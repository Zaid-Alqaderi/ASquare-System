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
    IEmployeeStore employees,
    IEmployeeSessionStore sessions,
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

        var employee = await employees.GetByIdAsync(current.EmployeeId, cancellationToken);
        if (employee is null)
        {
            return IdentityResult<RefreshSessionResult>.Failure(IdentityErrorCodes.NotFound, "Employee was not found.");
        }

        if (current.BoundAuthenticationVersion != employee.AuthenticationVersion)
        {
            current.RevokedAt = now;
            await employees.SaveChangesAsync(cancellationToken);
            return IdentityResult<RefreshSessionResult>.Failure(
                IdentityErrorCodes.Revoked,
                "The session is no longer valid.");
        }

        var issued = sessionTokens.Create();
        var replacement = SessionFactory.Create(employee.Id, employee.AuthenticationVersion, issued.TokenHash, now);
        current.RevokedAt = now;
        current.ReplacedBySessionId = replacement.Id;
        await sessions.AddAsync(replacement, cancellationToken);
        await employees.SaveChangesAsync(cancellationToken);
        return IdentityResult<RefreshSessionResult>.Success(new RefreshSessionResult(replacement.Id, issued.Token));
    }
}
