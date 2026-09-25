using A.Square.InternalSystem.Identity.Application.Ports;

namespace A.Square.InternalSystem.Identity.Application.Credentials.SuspendCredential;

/// <param name="EmployeeId">The employee whose credential is suspended.</param>
/// <param name="ActorEmployeeId">
/// The administrator who asked for it, recorded as the audit actor with <paramref name="EmployeeId"/> as the resource.
/// Null (no acting employee) keeps the employee as both actor and subject.
/// </param>
public sealed record SuspendCredentialCommand(Guid EmployeeId, Guid? ActorEmployeeId = null);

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
                command.ActorEmployeeId ?? credential.EmployeeId,
                IdentityAuditCodes.CredentialSuspended,
                Denied: false,
                AuthenticationVersion: credential.AuthenticationVersion,
                ResourceId: credential.EmployeeId),
            cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return IdentityResult.Success();
    }
}
