using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Application.MachineClients.RevokeCredential;
using A.Square.InternalSystem.Identity.Domain.MachineClients;

namespace A.Square.InternalSystem.Identity.Application.MachineClients.ManagedCredentials;

/// <summary>Secret Management: revokes every active version and disables the credential identity itself.</summary>
public sealed record RevokeManagedCredentialCommand(Guid MachineClientId, Guid PerformedByEmployeeId);

public interface IRevokeManagedCredential
{
    Task<IdentityResult> ExecuteAsync(RevokeManagedCredentialCommand command, CancellationToken cancellationToken);
}

public sealed class RevokeManagedCredentialHandler(
    IIdentityUnitOfWork unitOfWork,
    IMachineClientStore machineClients,
    IWorkerStore workers,
    IRevokeMachineClientCredential revoke,
    TimeProvider timeProvider) : IRevokeManagedCredential
{
    public async Task<IdentityResult> ExecuteAsync(RevokeManagedCredentialCommand command, CancellationToken cancellationToken)
    {
        // Internal / Workers is a fixed infrastructure set (see WorkerCredentialMapper). Revoke is not offered
        // for that tab — rotate stays available; workers cannot be disabled from Secret Management.
        var worker = await workers.GetByIdAsync(command.MachineClientId, cancellationToken);
        if (worker is not null)
        {
            return IdentityResult.Failure(
                IdentityErrorCodes.InvalidRequest,
                "Internal workers cannot be revoked from Secret Management.");
        }

        var client = await machineClients.GetByIdAsync(command.MachineClientId, cancellationToken);
        if (client is null)
        {
            return IdentityResult.Failure(IdentityErrorCodes.NotFound, "Credential was not found.");
        }

        var active = await machineClients.ListActiveCredentialsAsync(client.Id, cancellationToken);
        foreach (var credential in active)
        {
            var result = await revoke.ExecuteAsync(new RevokeMachineClientCredentialCommand(credential.Id), cancellationToken);
            if (!result.Succeeded)
            {
                return result;
            }
        }

        if (client.Status == MachineClientStatus.Active)
        {
            var now = timeProvider.GetUtcNow();
            client.Status = MachineClientStatus.Disabled;
            client.DisabledAt = now;
            client.UpdatedAt = now;
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return IdentityResult.Success();
    }
}
