using A.Square.InternalSystem.Identity.Application.Ports;

namespace A.Square.InternalSystem.Identity.Application.Sessions.RevokeAllSessions;

public sealed record RevokeAllSessionsCommand(Guid EmployeeId, bool IncrementAuthenticationVersion = true);

public interface IRevokeAllSessions
{
    Task<IdentityResult> ExecuteAsync(RevokeAllSessionsCommand command, CancellationToken cancellationToken);
}

public sealed class RevokeAllSessionsHandler(
    IEmployeeCredentialStore credentials,
    IEmployeeSessionStore sessions,
    IIdentityUnitOfWork unitOfWork,
    TimeProvider timeProvider) : IRevokeAllSessions
{
    public async Task<IdentityResult> ExecuteAsync(
        RevokeAllSessionsCommand command,
        CancellationToken cancellationToken)
    {
        var credential = await credentials.GetActiveByEmployeeIdAsync(command.EmployeeId, cancellationToken);
        if (credential is null)
        {
            return IdentityResult.Failure(IdentityErrorCodes.NotFound, "Employee was not found.");
        }

        var now = timeProvider.GetUtcNow();
        await RevokeActiveSessions.ExecuteAsync(sessions, credential.EmployeeId, now, cancellationToken);
        if (command.IncrementAuthenticationVersion)
        {
            credential.AuthenticationVersion++;
        }

        credential.UpdatedAt = now;
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return IdentityResult.Success();
    }
}
