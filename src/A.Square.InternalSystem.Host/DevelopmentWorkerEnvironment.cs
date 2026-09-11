using A.Square.InternalSystem.Identity.Infrastructure.Persistence.Seeding;

namespace A.Square.InternalSystem.Host;

internal static class DevelopmentWorkerEnvironment
{
    public static void Apply(string contentRootPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(contentRootPath);
        var identityEnv = Path.GetFullPath(Path.Combine(
            contentRootPath,
            "..",
            "..",
            "infrastructure",
            "cloudflare",
            "zero-trust-environment",
            "human-identity",
            "worker",
            ".env"));
        var mfaVars = Path.GetFullPath(Path.Combine(
            contentRootPath,
            "..",
            "..",
            "infrastructure",
            "cloudflare",
            "zero-trust-environment",
            "mfa",
            "worker",
            ".dev.vars"));

        Environment.SetEnvironmentVariable(
            IdentityWorkerSeeder.NameConfigurationKey,
            IdentityWorkerSeeder.IdentityWorkerName);
        var identitySecret = LocalDotEnv.ReadKey(identityEnv, IdentityWorkerSeeder.SecretConfigurationKey);
        if (!string.IsNullOrWhiteSpace(identitySecret)
            && string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(IdentityWorkerSeeder.SecretConfigurationKey)))
        {
            Environment.SetEnvironmentVariable(IdentityWorkerSeeder.SecretConfigurationKey, identitySecret);
        }

        var mfaSecret = LocalDotEnv.ReadKey(mfaVars, IdentityWorkerSeeder.SecretConfigurationKey);
        if (!string.IsNullOrWhiteSpace(mfaSecret))
        {
            Environment.SetEnvironmentVariable("MFA_WORKER_SECRET_KEY", mfaSecret);
        }
    }
}
