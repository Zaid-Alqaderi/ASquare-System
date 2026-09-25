using A.Square.InternalSystem.Identity.Application.Authentication.Logout;
using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Application.Sessions.RevokeAllSessions;

namespace A.Square.InternalSystem.Identity.Application.Sessions.EndBrowserSession;

/// <summary>
/// The refresh cookie is scoped to the refresh route (D-037), so logout normally cannot see it. When it is absent,
/// <paramref name="EmployeeId"/> (from the access cookie) identifies whose sessions to end instead.
/// </summary>
public sealed record EndBrowserSessionCommand(string? RefreshToken, Guid? EmployeeId = null);

public interface IEndBrowserSession
{
    Task<IdentityResult> ExecuteAsync(EndBrowserSessionCommand command, CancellationToken cancellationToken);
}

public sealed class EndBrowserSessionHandler(
    IEmployeeSessionStore sessions,
    ISessionTokenProvider sessionTokens,
    ILogout logout,
    IRevokeAllSessions revokeAll) : IEndBrowserSession
{
    public async Task<IdentityResult> ExecuteAsync(
        EndBrowserSessionCommand command,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(command.RefreshToken))
        {
            if (command.EmployeeId is null)
            {
                return IdentityResult.Success();
            }

            var revoked = await revokeAll.ExecuteAsync(
                new RevokeAllSessionsCommand(command.EmployeeId.Value, IncrementAuthenticationVersion: false),
                cancellationToken);
            return revoked.Succeeded || revoked.Error?.Code == IdentityErrorCodes.NotFound
                ? IdentityResult.Success()
                : revoked;
        }

        var session = await sessions.GetActiveByRefreshHashAsync(
            sessionTokens.Hash(command.RefreshToken),
            cancellationToken);
        if (session is null)
        {
            return IdentityResult.Success();
        }

        var result = await logout.ExecuteAsync(new LogoutCommand(session.Id), cancellationToken);
        if (!result.Succeeded && result.Error?.Code == IdentityErrorCodes.NotFound)
        {
            return IdentityResult.Success();
        }

        return result;
    }
}
