using A.Square.InternalSystem.Identity.Application;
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
    public static readonly Guid MfaWorkerId = Guid.Parse("40000000-0000-0000-0000-000000000011");
    public const string IdentityWorkerName = IdentityWorkers.HumanIdentity;
    public const string MfaWorkerName = IdentityWorkers.Mfa;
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
        var hash = secretHasher.Hash(secret);
        var now = timeProvider.GetUtcNow();
        var existing = await dbContext.Set<Worker>()
            .SingleOrDefaultAsync(worker => worker.Name == trimmedName, cancellationToken);
        if (existing is not null)
        {
            if (existing.SecretHash == hash
                && existing.PreviousSecretHash is null
                && existing.PreviousSecretExpiresAt is null)
            {
                return;
            }

            existing.SecretHash = hash;
            existing.PreviousSecretHash = null;
            existing.PreviousSecretExpiresAt = null;
            existing.UpdatedAt = now;
            await dbContext.SaveChangesAsync(cancellationToken);
            return;
        }

        var id = trimmedName switch
        {
            IdentityWorkerName => IdentityWorkerId,
            MfaWorkerName => MfaWorkerId,
            _ => Guid.NewGuid(),
        };
        dbContext.Set<Worker>().Add(IdentityWorkerFactory.CreateActive(trimmedName, hash, now, id));
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
