using A.Square.InternalSystem.Identity.Application.Ports;

namespace A.Square.InternalSystem.Identity.Application.Credentials.SuspendCredential;

public sealed record SuspendCredentialCommand(Guid EmployeeId);

public interface ISuspendCredential
{
    Task<IdentityResult> ExecuteAsync(SuspendCredentialCommand command, CancellationToken cancellationToken);
}

/// <summary>
/// Suspends an employee's ability to sign in (credential-level state, D-028). It does not touch employment
/// status, which Organization owns. Existing sessions end immediately.
/// </summary>
public sealed class SuspendCredentialHandler(
    IEmployeeCredentialStore credentials,
    IEmployeeSessionStore sessions,
    IIdentityUnitOfWork unitOfWork,
    IIdentityAuditWriter audit,
    TimeProvider timeProvider) : ISuspendCredential
{
    public async Task<IdentityResult> ExecuteAsync(SuspendCredentialCommand command, CancellationToken cancellationToken)
    {
        var credential = await credentials.GetActiveByEmployeeIdAsync(command.EmployeeId, cancellationToken);
        if (credential is null)
        {
            return IdentityResult.Failure(IdentityErrorCodes.NotFound, "Employee was not found.");
        }

        if (credential.IsSuspended)
        {
            return IdentityResult.Success();
        }

        var now = timeProvider.GetUtcNow();
        credential.SuspendedAt = now;
        credential.AuthenticationVersion++;
        credential.UpdatedAt = now;
        await RevokeActiveSessions.ExecuteAsync(sessions, credential.EmployeeId, now, cancellationToken);
        await audit.RecordAsync(
            new IdentityAuditEvent(
                credential.EmployeeId,
                IdentityAuditCodes.CredentialSuspended,
                Denied: false,
                AuthenticationVersion: credential.AuthenticationVersion),
            cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return IdentityResult.Success();
    }
}
