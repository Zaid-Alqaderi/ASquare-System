using A.Square.InternalSystem.Identity.Infrastructure.Persistence.Seeding;
using A.Square.InternalSystem.Identity.Infrastructure.Security;

namespace A.Square.InternalSystem.Host;

internal static class DevelopmentWorkerEnvironment
{
    private static readonly string[] WorkerSecretFiles = [".env", ".dev.vars"];

    public static IReadOnlyList<IdentityWorkerSeed> LoadWorkers(string contentRootPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(contentRootPath);
        // Locate the repository by its solution file, not by counting ".." from the content root: the content root is
        // the working directory, which is the repository root, the project folder or an IDE output folder.
        var repositoryRoot = IdentityKeyDirectory.FindRepositoryRoot(
                contentRootPath,
                Directory.GetCurrentDirectory(),
                AppContext.BaseDirectory)
            ?? Path.GetFullPath(Path.Combine(contentRootPath, "..", ".."));
        var zeroTrustRoot = Path.Combine(
            repositoryRoot,
            "infrastructure",
            "cloudflare",
            "zero-trust-environment");
        if (!Directory.Exists(zeroTrustRoot))
        {
            return [];
        }

        var workers = new Dictionary<string, IdentityWorkerSeed>(StringComparer.Ordinal);
        foreach (var componentDirectory in Directory.GetDirectories(zeroTrustRoot))
        {
            var workerDirectory = Path.Combine(componentDirectory, "worker");
            var seed = ReadWorker(workerDirectory);
            if (seed is null)
            {
                continue;
            }

            workers.TryAdd(seed.Value.Name, seed.Value);
        }

        return workers.Values
            .OrderBy(worker => worker.Name, StringComparer.Ordinal)
            .ToArray();
    }

    private static IdentityWorkerSeed? ReadWorker(string workerDirectory)
    {
        if (!Directory.Exists(workerDirectory))
        {
            return null;
        }

        string? name = null;
        string? secret = null;
        foreach (var fileName in WorkerSecretFiles)
        {
            var path = Path.Combine(workerDirectory, fileName);
            name ??= ReadTrimmed(path, IdentityWorkerSeeder.NameConfigurationKey);
            secret ??= ReadTrimmed(path, IdentityWorkerSeeder.SecretConfigurationKey);
            if (name is not null && secret is not null)
            {
                return new IdentityWorkerSeed(name, secret);
            }
        }

        return null;
    }

    private static string? ReadTrimmed(string path, string key)
    {
        var value = LocalDotEnv.ReadKey(path, key);
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
