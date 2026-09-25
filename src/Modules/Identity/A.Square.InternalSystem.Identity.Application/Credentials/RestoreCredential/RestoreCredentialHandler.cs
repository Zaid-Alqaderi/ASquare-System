using A.Square.InternalSystem.Identity.Application.Ports;

namespace A.Square.InternalSystem.Identity.Application.Credentials.RestoreCredential;

/// <param name="EmployeeId">The employee whose credential is restored.</param>
/// <param name="ActorEmployeeId">
/// The administrator who asked for it, recorded as the audit actor with <paramref name="EmployeeId"/> as the resource.
/// Null (no acting employee) keeps the employee as both actor and subject.
/// </param>
public sealed record RestoreCredentialCommand(Guid EmployeeId, Guid? ActorEmployeeId = null);

public interface IRestoreCredential
{
    Task<IdentityResult> ExecuteAsync(RestoreCredentialCommand command, CancellationToken cancellationToken);
}

/// <summary>Lifts a suspension and any lockout so the employee can sign in again (credential-level state, D-028).</summary>
public sealed class RestoreCredentialHandler(
    IEmployeeCredentialStore credentials,
    IIdentityUnitOfWork unitOfWork,
    IIdentityAuditWriter audit,
    TimeProvider timeProvider) : IRestoreCredential
{
    public async Task<IdentityResult> ExecuteAsync(RestoreCredentialCommand command, CancellationToken cancellationToken)
    {
        var credential = await credentials.GetActiveByEmployeeIdAsync(command.EmployeeId, cancellationToken);
        if (credential is null)
        {
            return IdentityResult.Failure(IdentityErrorCodes.NotFound, "Employee was not found.");
        }

        if (!credential.IsSuspended && !credential.IsLocked && credential.LockoutUntil is null && credential.FailedLoginCount == 0)
        {
            return IdentityResult.Failure(
                IdentityErrorCodes.InvalidRequest,
                "The credential is not suspended or locked.");
        }

        var now = timeProvider.GetUtcNow();
        credential.SuspendedAt = null;
        IdentityLockoutPolicy.ClearFailures(credential, now);
        credential.AuthenticationVersion++;
        await audit.RecordAsync(
            new IdentityAuditEvent(
                command.ActorEmployeeId ?? credential.EmployeeId,
                IdentityAuditCodes.CredentialRestored,
                Denied: false,
                AuthenticationVersion: credential.AuthenticationVersion,
                ResourceId: credential.EmployeeId),
            cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return IdentityResult.Success();
    }
}
