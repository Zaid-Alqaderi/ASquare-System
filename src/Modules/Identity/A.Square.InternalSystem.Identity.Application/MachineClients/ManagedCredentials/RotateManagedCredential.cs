using A.Square.InternalSystem.Identity.Application.MachineClients.RotateCredential;
using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.Workers;

namespace A.Square.InternalSystem.Identity.Application.MachineClients.ManagedCredentials;

/// <summary>Secret Management: rotates a credential, revoking every prior version immediately (an admin-driven cutover).</summary>
public sealed record RotateManagedCredentialCommand(Guid MachineClientId, Guid PerformedByEmployeeId);

public sealed record RotateManagedCredentialResult(Guid MachineClientId, string ClientId, Guid CredentialId, string Secret);

public interface IRotateManagedCredential
{
    Task<IdentityResult<RotateManagedCredentialResult>> ExecuteAsync(
        RotateManagedCredentialCommand command,
        CancellationToken cancellationToken);
}

public sealed class RotateManagedCredentialHandler(
    IIdentityUnitOfWork unitOfWork,
    IIdentityAuditWriter audit,
    IMachineClientStore machineClients,
    IWorkerStore workers,
    IWorkerSecretHasher workerSecretHasher,
    ISecureTokenGenerator tokens,
    TimeProvider timeProvider,
    IRotateMachineClientCredential rotate) : IRotateManagedCredential
{
    public async Task<IdentityResult<RotateManagedCredentialResult>> ExecuteAsync(
        RotateManagedCredentialCommand command,
        CancellationToken cancellationToken)
    {
        // The Internal / Workers tab is backed by the fixed Worker set rather than MachineClient (see
        // WorkerCredentialMapper); try it first since it is the cheaper lookup (three rows).
        var worker = await workers.GetByIdAsync(command.MachineClientId, cancellationToken);
        if (worker is not null)
        {
            return await RotateWorkerAsync(worker, command.PerformedByEmployeeId, cancellationToken);
        }

        var client = await machineClients.GetByIdAsync(command.MachineClientId, cancellationToken);
        if (client is null)
        {
            return IdentityResult<RotateManagedCredentialResult>.Failure(IdentityErrorCodes.NotFound, "Credential was not found.");
        }

        var result = await rotate.ExecuteAsync(
            new RotateMachineClientCredentialCommand(client.ClientId, RevokeExisting: true, command.PerformedByEmployeeId),
            cancellationToken);
        if (!result.Succeeded)
        {
            return IdentityResult<RotateManagedCredentialResult>.Failure(result.Error!.Code, result.Error.Message);
        }

        // Rotate's own audit event stays self-attributed to the machine client (D-028, unchanged); record the
        // employee-facing "the secret was shown" event separately, the same as Create.
        await audit.RecordAsync(
            new IdentityAuditEvent(
                command.PerformedByEmployeeId,
                IdentityAuditCodes.MachineClientCredentialRevealed,
                Denied: false,
                Actor: IdentityAuditActor.Employee,
                ResourceId: result.Value!.CredentialId),
            cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return IdentityResult<RotateManagedCredentialResult>.Success(
            new RotateManagedCredentialResult(client.Id, client.ClientId, result.Value.CredentialId, result.Value.Secret));
    }

    /// <summary>
    /// Admin-driven rotation of a worker's own secret (distinct from <see cref="IRotateWorkerSecret"/>, which is the
    /// worker rotating its own secret). The old secret keeps working for <see cref="IdentityDurations.WorkerSecretOverlap"/>,
    /// same overlap window as self-rotation, so the deployed worker has time to pick up the new value.
    /// </summary>
    private async Task<IdentityResult<RotateManagedCredentialResult>> RotateWorkerAsync(
        Worker worker,
        Guid performedByEmployeeId,
        CancellationToken cancellationToken)
    {
        if (worker.Status != WorkerStatus.Active || worker.DisabledAt is not null)
        {
            return IdentityResult<RotateManagedCredentialResult>.Failure(IdentityErrorCodes.NotFound, "Worker was not found.");
        }

        var secret = tokens.Generate();
        var now = timeProvider.GetUtcNow();
        worker.PreviousSecretHash = worker.SecretHash;
        worker.PreviousSecretExpiresAt = now.Add(IdentityDurations.WorkerSecretOverlap);
        worker.SecretHash = workerSecretHasher.Hash(secret);
        worker.UpdatedAt = now;

        await audit.RecordAsync(
            new IdentityAuditEvent(
                performedByEmployeeId,
                IdentityAuditCodes.WorkerSecretAdminRotated,
                Denied: false,
                Actor: IdentityAuditActor.Employee,
                ResourceId: worker.Id),
            cancellationToken);
        await workers.SaveChangesAsync(cancellationToken);

        return IdentityResult<RotateManagedCredentialResult>.Success(
            new RotateManagedCredentialResult(worker.Id, worker.Name, worker.Id, secret));
    }
}
