using A.Square.InternalSystem.Identity.Infrastructure.Persistence.Seeding;

namespace A.Square.InternalSystem.Host;

internal static class DevelopmentWorkerEnvironment
{
    private static readonly HashSet<string> WorkerKeys =
    [
        IdentityWorkerSeeder.NameConfigurationKey,
        IdentityWorkerSeeder.SecretConfigurationKey,
    ];

    public static void Apply(string contentRootPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(contentRootPath);
        var envPath = Path.GetFullPath(Path.Combine(
            contentRootPath,
            "..",
            "..",
            "infrastructure",
            "cloudflare",
            "zero-trust-environment",
            "human-identity",
            "worker",
            ".env"));
        LocalDotEnv.ApplyFile(envPath, WorkerKeys);
    }
}
