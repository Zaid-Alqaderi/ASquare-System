using A.Square.InternalSystem.Identity.Application.Ports;

namespace A.Square.InternalSystem.Identity.Application.MachineClients.RevokeCredential;

public sealed record RevokeMachineClientCredentialCommand(Guid CredentialId);

public interface IRevokeMachineClientCredential
{
    Task<IdentityResult> ExecuteAsync(
        RevokeMachineClientCredentialCommand command,
        CancellationToken cancellationToken);
}

public sealed class RevokeMachineClientCredentialHandler(
    IIdentityUnitOfWork unitOfWork,
    IIdentityAuditWriter audit,
    IMachineClientStore machineClients,
    TimeProvider timeProvider) : IRevokeMachineClientCredential
{
    public async Task<IdentityResult> ExecuteAsync(
        RevokeMachineClientCredentialCommand command,
        CancellationToken cancellationToken)
    {
        var credential = await machineClients.GetCredentialByIdAsync(command.CredentialId, cancellationToken);
        if (credential is null)
        {
            return IdentityResult.Failure(IdentityErrorCodes.NotFound, "Machine client credential was not found.");
        }

        if (credential.RevokedAt is null)
        {
            credential.RevokedAt = timeProvider.GetUtcNow();
            await audit.RecordAsync(
                new IdentityAuditEvent(
                    credential.MachineClientId,
                    IdentityAuditCodes.MachineClientCredentialRevoked,
                    Denied: false,
                    Actor: IdentityAuditActor.MachineClient,
                    ResourceId: credential.Id),
                cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return IdentityResult.Success();
    }
}
