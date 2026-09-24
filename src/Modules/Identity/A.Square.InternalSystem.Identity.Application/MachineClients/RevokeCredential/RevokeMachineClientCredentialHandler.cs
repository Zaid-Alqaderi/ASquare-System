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
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return IdentityResult.Success();
    }
}
