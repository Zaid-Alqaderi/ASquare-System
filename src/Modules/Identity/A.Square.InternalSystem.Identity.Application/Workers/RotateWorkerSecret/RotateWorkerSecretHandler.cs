using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.Workers;

namespace A.Square.InternalSystem.Identity.Application.Workers.RotateWorkerSecret;

public sealed record RotateWorkerSecretResult(string Secret);

public interface IRotateWorkerSecret
{
    Task<IdentityResult<RotateWorkerSecretResult>> ExecuteAsync(
        Guid workerId,
        CancellationToken cancellationToken);
}

public sealed class RotateWorkerSecretHandler(
    IWorkerStore workers,
    IIdentityAuditWriter audit,
    IWorkerSecretHasher hasher,
    ISecureTokenGenerator tokens,
    TimeProvider timeProvider) : IRotateWorkerSecret
{
    public async Task<IdentityResult<RotateWorkerSecretResult>> ExecuteAsync(
        Guid workerId,
        CancellationToken cancellationToken)
    {
        var worker = await workers.GetByIdAsync(workerId, cancellationToken);
        if (worker is null || worker.Status != WorkerStatus.Active || worker.DisabledAt is not null)
        {
            return IdentityResult<RotateWorkerSecretResult>.Failure(
                IdentityErrorCodes.Unauthorized,
                "Worker authentication is required.");
        }

        var secret = tokens.Generate();
        var now = timeProvider.GetUtcNow();
        worker.PreviousSecretHash = worker.SecretHash;
        worker.PreviousSecretExpiresAt = now.Add(IdentityDurations.WorkerSecretOverlap);
        worker.SecretHash = hasher.Hash(secret);
        worker.UpdatedAt = now;
        await audit.RecordAsync(
            new IdentityAuditEvent(
                worker.Id,
                IdentityAuditCodes.WorkerSecretRotated,
                Denied: false,
                Actor: IdentityAuditActor.Worker,
                ResourceId: worker.Id),
            cancellationToken);
        await workers.SaveChangesAsync(cancellationToken);
        return IdentityResult<RotateWorkerSecretResult>.Success(new RotateWorkerSecretResult(secret));
    }
}
