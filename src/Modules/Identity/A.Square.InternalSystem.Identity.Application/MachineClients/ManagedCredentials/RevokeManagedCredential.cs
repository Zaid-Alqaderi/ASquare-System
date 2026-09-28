using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Application.MachineClients.RevokeCredential;
using A.Square.InternalSystem.Identity.Domain.MachineClients;
using A.Square.InternalSystem.Identity.Domain.Workers;

namespace A.Square.InternalSystem.Identity.Application.MachineClients.ManagedCredentials;

/// <summary>Secret Management: revokes every active version and disables the credential identity itself (a terminal action; see D-028).</summary>
public sealed record RevokeManagedCredentialCommand(Guid MachineClientId, Guid PerformedByEmployeeId);

public interface IRevokeManagedCredential
{
    Task<IdentityResult> ExecuteAsync(RevokeManagedCredentialCommand command, CancellationToken cancellationToken);
}

public sealed class RevokeManagedCredentialHandler(
    IIdentityUnitOfWork unitOfWork,
    IIdentityAuditWriter audit,
    IMachineClientStore machineClients,
    IWorkerStore workers,
    IRevokeMachineClientCredential revoke,
    TimeProvider timeProvider) : IRevokeManagedCredential
{
    public async Task<IdentityResult> ExecuteAsync(RevokeManagedCredentialCommand command, CancellationToken cancellationToken)
    {
        // The Internal / Workers tab is backed by the fixed Worker set rather than MachineClient (see
        // WorkerCredentialMapper); try it first since it is the cheaper lookup (three rows).
        var worker = await workers.GetByIdAsync(command.MachineClientId, cancellationToken);
        if (worker is not null)
        {
            return await DisableWorkerAsync(worker, command.PerformedByEmployeeId, cancellationToken);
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

    /// <summary>Disables the worker's secret immediately; there is no admin path back to Active from here (see D-028).</summary>
    private async Task<IdentityResult> DisableWorkerAsync(
        Worker worker,
        Guid performedByEmployeeId,
        CancellationToken cancellationToken)
    {
        if (worker.Status != WorkerStatus.Active || worker.DisabledAt is not null)
        {
            return IdentityResult.Success();
        }

        var now = timeProvider.GetUtcNow();
        worker.Status = WorkerStatus.Disabled;
        worker.DisabledAt = now;
        worker.UpdatedAt = now;

        await audit.RecordAsync(
            new IdentityAuditEvent(
                performedByEmployeeId,
                IdentityAuditCodes.WorkerDisabled,
                Denied: false,
                Actor: IdentityAuditActor.Employee,
                ResourceId: worker.Id),
            cancellationToken);
        await workers.SaveChangesAsync(cancellationToken);

        return IdentityResult.Success();
    }
}
