namespace A.Square.InternalSystem.FileStorage.Infrastructure;

internal static class StoragePathGuard
{
    public static void EnsureSafeRelativePath(string? relativePath, string parameterName)
    {
        if (relativePath is null)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(relativePath))
        {
            throw new ArgumentException("Relative path must not be empty.", parameterName);
        }

        if (Path.IsPathRooted(relativePath))
        {
            throw new ArgumentException("Absolute paths are not allowed.", parameterName);
        }

        var normalized = relativePath.Replace('\\', '/');
        if (normalized.Contains("..", StringComparison.Ordinal))
        {
            throw new ArgumentException("Path traversal is not allowed.", parameterName);
        }

        foreach (var segment in normalized.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            if (segment is "." or "..")
            {
                throw new ArgumentException("Path traversal is not allowed.", parameterName);
            }
        }
    }

    public static string ResolveUnderRoot(string rootFullPath, string? relativeDirectory, string fileName)
    {
        EnsureSafeRelativePath(relativeDirectory, nameof(relativeDirectory));

        var safeFileName = Path.GetFileName(fileName);
        if (string.IsNullOrWhiteSpace(safeFileName) || safeFileName is "." or "..")
        {
            throw new ArgumentException("File name is invalid.", nameof(fileName));
        }

        var directoryFullPath = string.IsNullOrWhiteSpace(relativeDirectory)
            ? rootFullPath
            : CombineAndEnsureUnderRoot(rootFullPath, relativeDirectory);

        var fullPath = Path.GetFullPath(Path.Combine(directoryFullPath, safeFileName));
        EnsureUnderRoot(rootFullPath, fullPath);
        return fullPath;
    }

    public static string ResolveRelativePathUnderRoot(string rootFullPath, string relativePath)
    {
        EnsureSafeRelativePath(relativePath, nameof(relativePath));

        var fullPath = CombineAndEnsureUnderRoot(rootFullPath, relativePath);
        if (!File.Exists(fullPath) && !Directory.Exists(fullPath))
        {
            throw new FileNotFoundException("The storage path does not exist.", relativePath);
        }

        return fullPath;
    }

    public static string CombineAndEnsureUnderRoot(string rootFullPath, string relativePath)
    {
        var normalizedRelative = relativePath.Replace('\\', Path.DirectorySeparatorChar);
        var fullPath = Path.GetFullPath(Path.Combine(rootFullPath, normalizedRelative));
        EnsureUnderRoot(rootFullPath, fullPath);
        return fullPath;
    }

    public static string ToStorageRelativePath(string rootFullPath, string absolutePath)
    {
        var root = rootFullPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            + Path.DirectorySeparatorChar;
        if (!absolutePath.StartsWith(root, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Path is outside the storage root.");
        }

        var relative = absolutePath[root.Length..];
        return relative.Replace('\\', '/');
    }

    internal static void EnsureUnderRoot(string rootFullPath, string candidateFullPath)
    {
        var root = rootFullPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            + Path.DirectorySeparatorChar;
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (!candidateFullPath.StartsWith(root, comparison))
        {
            throw new ArgumentException("Path is outside the storage root.");
        }
    }
}
