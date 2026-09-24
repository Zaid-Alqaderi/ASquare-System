namespace A.Square.InternalSystem.Host;

internal static class LocalDotEnv
{
    public static void ApplyRepoFile()
    {
        if (IsRunningUnderTestHost())
        {
            return;
        }

        var path = FindFromAncestors(".env");
        if (path is null)
        {
            return;
        }

        ApplyFile(path);
    }

    public static void ApplyFile(string path, IReadOnlySet<string>? allowedKeys = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (!File.Exists(path))
        {
            return;
        }

        foreach (var (key, value) in Parse(path))
        {
            if (allowedKeys is not null && !allowedKeys.Contains(key))
            {
                continue;
            }

            if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(key)))
            {
                continue;
            }

            Environment.SetEnvironmentVariable(key, value);
        }
    }

    public static string? FindFromAncestors(string fileName, string? startDirectory = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        var starts = startDirectory is null
            ? new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory }
            : [startDirectory];

        foreach (var start in starts)
        {
            var directory = new DirectoryInfo(start);
            while (directory is not null)
            {
                var candidate = Path.Combine(directory.FullName, fileName);
                if (File.Exists(candidate))
                {
                    return Path.GetFullPath(candidate);
                }

                directory = directory.Parent;
            }
        }

        return null;
    }

    private static IEnumerable<(string Key, string Value)> Parse(string path)
    {
        foreach (var line in File.ReadAllLines(path))
        {
            var trimmed = line.Trim();
            if (trimmed.Length == 0 || trimmed.StartsWith('#'))
            {
                continue;
            }

            var separator = trimmed.IndexOf('=');
            if (separator <= 0)
            {
                continue;
            }

            var key = trimmed[..separator].Trim();
            var value = Unquote(trimmed[(separator + 1)..].Trim());
            if (key.Length == 0)
            {
                continue;
            }

            yield return (key, value);
        }
    }

    public static string? ReadKey(string path, string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        if (!File.Exists(path))
        {
            return null;
        }

        foreach (var (candidate, value) in Parse(path))
        {
            if (string.Equals(candidate, key, StringComparison.Ordinal))
            {
                return value;
            }
        }

        return null;
    }

    private static string Unquote(string value)
    {
        if (value.Length >= 2 &&
            ((value[0] == '"' && value[^1] == '"') || (value[0] == '\'' && value[^1] == '\'')))
        {
            return value[1..^1];
        }

        return value;
    }

    private static bool IsRunningUnderTestHost()
    {
        var entryName = System.Reflection.Assembly.GetEntryAssembly()?.GetName().Name;
        return entryName is not null &&
               (entryName.Contains("testhost", StringComparison.OrdinalIgnoreCase) ||
                entryName.Contains("Tests", StringComparison.OrdinalIgnoreCase));
    }
}
