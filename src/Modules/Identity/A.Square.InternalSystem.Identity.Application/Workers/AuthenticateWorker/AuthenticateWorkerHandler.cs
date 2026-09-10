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
    IWorkerSecretHasher hasher) : IAuthenticateWorker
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
        var worker = await workers.GetActiveBySecretHashAsync(secretHash, cancellationToken);
        if (worker is null || !hasher.AreEqual(secretHash, worker.SecretHash))
        {
            return IdentityResult<AuthenticateWorkerResult>.Failure(
                IdentityErrorCodes.Unauthorized,
                "Worker authentication is required.");
        }

        return IdentityResult<AuthenticateWorkerResult>.Success(
            new AuthenticateWorkerResult(worker.Id, worker.Name));
    }
}
