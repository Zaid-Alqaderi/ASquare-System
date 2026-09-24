using A.Square.InternalSystem.Identity.Application.Ports;

namespace A.Square.InternalSystem.Identity.Application.Sessions.RevokeSession;

public sealed record RevokeSessionCommand(Guid SessionId);

public interface IRevokeSession
{
    Task<IdentityResult> ExecuteAsync(RevokeSessionCommand command, CancellationToken cancellationToken);
}

public sealed class RevokeSessionHandler(
    IEmployeeSessionStore sessions,
    IIdentityUnitOfWork unitOfWork,
    TimeProvider timeProvider) : IRevokeSession
{
    public async Task<IdentityResult> ExecuteAsync(RevokeSessionCommand command, CancellationToken cancellationToken)
    {
        var session = await sessions.GetByIdAsync(command.SessionId, cancellationToken);
        if (session is null)
        {
            return IdentityResult.Failure(IdentityErrorCodes.NotFound, "Session was not found.");
        }

        if (session.RevokedAt is null)
        {
            session.RevokedAt = timeProvider.GetUtcNow();
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return IdentityResult.Success();
    }
}
