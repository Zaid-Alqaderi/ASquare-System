using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.Workers;
using A.Square.InternalSystem.Persistence;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Identity.Infrastructure.Persistence.Seeding;

public sealed class IdentityWorkerSeeder(
    InternalSystemDbContext dbContext,
    IWorkerSecretHasher secretHasher,
    TimeProvider timeProvider)
{
    public static readonly Guid IdentityWorkerId = Guid.Parse("40000000-0000-0000-0000-000000000010");
    public const string IdentityWorkerName = "identity-worker";
    public const string NameConfigurationKey = "WORKER_NAME";
    public const string SecretConfigurationKey = "WORKER_SECRET_KEY";

    public Task SeedAsync(CancellationToken cancellationToken = default) =>
        SeedAsync(
            Environment.GetEnvironmentVariable(NameConfigurationKey) ?? IdentityWorkerName,
            Environment.GetEnvironmentVariable(SecretConfigurationKey),
            cancellationToken);

    public async Task SeedAsync(string? name, string? secret, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(secret))
        {
            return;
        }

        var trimmedName = name.Trim();
        if (await dbContext.Set<Worker>().AnyAsync(worker => worker.Name == trimmedName, cancellationToken))
        {
            return;
        }

        var now = timeProvider.GetUtcNow();
        var id = string.Equals(trimmedName, IdentityWorkerName, StringComparison.Ordinal)
            ? IdentityWorkerId
            : Guid.NewGuid();
        dbContext.Set<Worker>().Add(IdentityWorkerFactory.CreateActive(
            trimmedName,
            secretHasher.Hash(secret),
            now,
            id));
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
