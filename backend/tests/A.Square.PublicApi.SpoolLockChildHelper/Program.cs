using A.Square.PublicApi.Modules.Submissions.Infrastructure;

namespace A.Square.PublicApi.SpoolLockChildHelper;

internal static class Program
{
    internal const int ExitSuccess = 0;
    internal const int ExitFailedLock = 2;
    internal const int ExitBootstrapFailure = 3;

    private static readonly HashSet<string> AllowedModes =
        new(StringComparer.Ordinal) { "hold", "crash" };

    private static int Main(string[] args)
    {
        try
        {
            if (args.Length < 5)
            {
                return ExitBootstrapFailure;
            }

            var mode = args[0];
            if (!AllowedModes.Contains(mode))
            {
                return ExitBootstrapFailure;
            }

            var root = args[1];
            var slot = int.Parse(args[2]);
            var ready = args[3];
            var release = args[4];

            using var security = SpoolFilesystemSecurityFactory.Create();
            security.BindRoot(root);
            var registry = new SpoolOsLockRegistry(
                security,
                Path.Combine(root, SqliteSpoolConstants.LockRegistryFileName),
                slotCount: 8);
            using var held = registry.TryAcquire(slot, TimeSpan.FromSeconds(5), TimeProvider.System, CancellationToken.None);
            if (held is null)
            {
                File.WriteAllText(ready, "failed");
                return ExitFailedLock;
            }

            File.WriteAllText(ready, "held");
            if (string.Equals(mode, "crash", StringComparison.Ordinal))
            {
                Environment.FailFast("spool-lock-child-crash");
            }

            var deadline = DateTime.UtcNow.AddSeconds(30);
            while (!File.Exists(release) && DateTime.UtcNow < deadline)
            {
                Thread.Sleep(25);
            }

            return File.Exists(release) ? ExitSuccess : ExitBootstrapFailure;
        }
        catch
        {
            return ExitBootstrapFailure;
        }
    }
}
