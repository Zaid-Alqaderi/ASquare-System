using A.Square.InternalSystem.Identity.Application.Ports;

namespace A.Square.InternalSystem.Identity.Application.Workers.AuthenticateWorker;

public sealed record AuthenticateWorkerResult(Guid WorkerId, string Name);

public interface IAuthenticateWorker
{
    Task<IdentityResult<AuthenticateWorkerResult>> ExecuteAsync(
        string bearerToken,
        CancellationToken cancellationToken);
}

public sealed class AuthenticateWorkerHandler(
    IWorkerStore workers,
    IWorkerSecretHasher hasher,
    TimeProvider timeProvider) : IAuthenticateWorker
{
    public async Task<IdentityResult<AuthenticateWorkerResult>> ExecuteAsync(
        string bearerToken,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(bearerToken))
        {
            return IdentityResult<AuthenticateWorkerResult>.Failure(
                IdentityErrorCodes.Unauthorized,
                "Worker authentication is required.");
        }

        var secretHash = hasher.Hash(bearerToken.Trim());
        var now = timeProvider.GetUtcNow();
        var worker = await workers.GetActiveBySecretHashAsync(secretHash, now, cancellationToken);
        if (worker is null)
        {
            return IdentityResult<AuthenticateWorkerResult>.Failure(
                IdentityErrorCodes.Unauthorized,
                "Worker authentication is required.");
        }

        var matchesCurrent = hasher.AreEqual(secretHash, worker.SecretHash);
        var matchesPrevious = worker.PreviousSecretHash is not null
            && worker.PreviousSecretExpiresAt is not null
            && worker.PreviousSecretExpiresAt > now
            && hasher.AreEqual(secretHash, worker.PreviousSecretHash);
        if (!matchesCurrent && !matchesPrevious)
        {
            return IdentityResult<AuthenticateWorkerResult>.Failure(
                IdentityErrorCodes.Unauthorized,
                "Worker authentication is required.");
        }

        return IdentityResult<AuthenticateWorkerResult>.Success(
            new AuthenticateWorkerResult(worker.Id, worker.Name));
    }
}
