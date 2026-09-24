using A.Square.InternalSystem.Identity.Application.Authentication.Logout;
using A.Square.InternalSystem.Identity.Application.Ports;

namespace A.Square.InternalSystem.Identity.Application.Sessions.EndBrowserSession;

public sealed record EndBrowserSessionCommand(string? RefreshToken);

public interface IEndBrowserSession
{
    Task<IdentityResult> ExecuteAsync(EndBrowserSessionCommand command, CancellationToken cancellationToken);
}

public sealed class EndBrowserSessionHandler(
    IEmployeeSessionStore sessions,
    ISessionTokenProvider sessionTokens,
    ILogout logout) : IEndBrowserSession
{
    public async Task<IdentityResult> ExecuteAsync(
        EndBrowserSessionCommand command,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(command.RefreshToken))
        {
            return IdentityResult.Success();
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
