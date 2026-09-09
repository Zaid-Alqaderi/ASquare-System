using A.Square.InternalSystem.Identity.Application.Ports;

namespace A.Square.InternalSystem.Identity.Application.Authentication.Logout;

public sealed record LogoutCommand(Guid SessionId);

public interface ILogout
{
    Task<IdentityResult> ExecuteAsync(LogoutCommand command, CancellationToken cancellationToken);
}

public sealed class LogoutHandler(
    IEmployeeSessionStore sessions,
    IEmployeeStore employees,
    TimeProvider timeProvider) : ILogout
{
    public async Task<IdentityResult> ExecuteAsync(LogoutCommand command, CancellationToken cancellationToken)
    {
        var session = await sessions.GetByIdAsync(command.SessionId, cancellationToken);
        if (session is null)
        {
            return IdentityResult.Failure(IdentityErrorCodes.NotFound, "Session was not found.");
        }

        if (session.RevokedAt is null)
        {
            session.RevokedAt = timeProvider.GetUtcNow();
            await employees.SaveChangesAsync(cancellationToken);
        }

        return IdentityResult.Success();
    }
}
