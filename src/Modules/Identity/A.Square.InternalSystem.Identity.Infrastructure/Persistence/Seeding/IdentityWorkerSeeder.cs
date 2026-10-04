using A.Square.InternalSystem.Identity.Application;
using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.Workers;
using A.Square.InternalSystem.Persistence.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Identity.Infrastructure.Persistence.Seeding;

public sealed class IdentityWorkerSeeder(
    IInternalSystemDbSession dbContext,
    IWorkerSecretHasher secretHasher,
    TimeProvider timeProvider)
{
    public static readonly Guid IdentityWorkerId = IdentityWorkerFactory.HumanIdentity.Id;
    public static readonly Guid MfaWorkerId = IdentityWorkerFactory.Mfa.Id;
    public const string IdentityWorkerName = IdentityWorkers.HumanIdentity;
    public const string MfaWorkerName = IdentityWorkers.Mfa;
    public const string NameConfigurationKey = "WORKER_NAME";
    public const string SecretConfigurationKey = "WORKER_SECRET_KEY";

    public Task SeedAsync(string? name, string? secret, CancellationToken cancellationToken = default) =>
        SeedAsync([new IdentityWorkerSeed(name ?? string.Empty, secret ?? string.Empty)], cancellationToken);

    public async Task SeedAsync(
        IEnumerable<IdentityWorkerSeed> workers,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(workers);

        var seeds = DistinctSeeds(workers);
        if (seeds.Count == 0)
        {
            return;
        }

        var names = seeds.Select(seed => seed.Name).ToArray();
        var existing = await dbContext.Set<Worker>()
            .Where(worker => names.Contains(worker.Name))
            .ToDictionaryAsync(worker => worker.Name, cancellationToken);
        var now = timeProvider.GetUtcNow();
        var changed = false;

        foreach (var seed in seeds)
        {
            var hash = secretHasher.Hash(seed.Secret);
            if (existing.TryGetValue(seed.Name, out var worker))
            {
                if (worker.SecretHash == hash
                    && worker.PreviousSecretHash is null
                    && worker.PreviousSecretExpiresAt is null)
                {
                    continue;
                }

                worker.SecretHash = hash;
                worker.PreviousSecretHash = null;
                worker.PreviousSecretExpiresAt = null;
                worker.UpdatedAt = now;
                changed = true;
                continue;
            }

            dbContext.Set<Worker>().Add(IdentityWorkerFactory.CreateActive(seed.Name, hash, now));
            changed = true;
        }

        if (changed)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
    }

    private static List<IdentityWorkerSeed> DistinctSeeds(IEnumerable<IdentityWorkerSeed> workers)
    {
        var seeds = new List<IdentityWorkerSeed>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var worker in workers)
        {
            if (string.IsNullOrWhiteSpace(worker.Name) || string.IsNullOrWhiteSpace(worker.Secret))
            {
                continue;
            }

            var name = worker.Name.Trim();
            if (!seen.Add(name))
            {
                continue;
            }

            seeds.Add(new IdentityWorkerSeed(name, worker.Secret));
        }

        return seeds;
    }
}
