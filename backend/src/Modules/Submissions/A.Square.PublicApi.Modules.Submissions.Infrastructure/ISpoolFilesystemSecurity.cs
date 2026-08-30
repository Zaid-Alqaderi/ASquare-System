using Microsoft.Win32.SafeHandles;

namespace A.Square.PublicApi.Modules.Submissions.Infrastructure;

internal enum SpoolFsEntryKind
{
    Absent,
    File,
    Directory,
    Other,
}

internal readonly record struct SpoolExclusiveFileResult(FileStream Stream, bool CreatedByThisAttempt);

/// <summary>
/// An open directory that is the security boundary for subsequent descriptor-relative
/// operations. The handle is non-inheritable / close-on-exec.
/// </summary>
internal sealed class SpoolDirectoryHandle : IDisposable
{
    internal SpoolDirectoryHandle(SafeFileHandle handle, string absolutePath)
    {
        Handle = handle ?? throw new ArgumentNullException(nameof(handle));
        if (handle.IsInvalid || handle.IsClosed)
        {
            throw new InvalidOperationException("The submission temp spool directory handle is invalid.");
        }

        AbsolutePath = SpoolPaths.Normalize(absolutePath);
    }

    internal SafeFileHandle Handle { get; }

    internal string AbsolutePath { get; }

    public void Dispose() => Handle.Dispose();
}

/// <summary>
/// Platform-specific guards for the local spool tree. Every member fails closed: an
/// unverifiable path, mount, owner, or permission set throws instead of degrading.
/// Filesystem mutations are descriptor/handle relative to an anchored root.
/// </summary>
internal interface ISpoolFilesystemSecurity : IDisposable
{
    string PlatformIdentity { get; }

    SpoolDirectoryHandle Root { get; }

    SpoolDirectoryHandle Data { get; }

    /// <summary>
    /// Opens (or exclusively creates) the secured spool root, retains an anchored directory
    /// descriptor/handle, and opens or creates <c>data/</c> the same way.
    /// </summary>
    void BindRoot(string path);

    SpoolDirectoryHandle OpenDirectory(SpoolDirectoryHandle parent, string name);

    SpoolDirectoryHandle CreateDirectoryExclusive(SpoolDirectoryHandle parent, string name);

    SpoolExclusiveFileResult CreateFileExclusive(SpoolDirectoryHandle parent, string name, int bufferSize);

    FileStream OpenFile(SpoolDirectoryHandle parent, string name, FileAccess access, FileShare share);

    void DeleteFile(SpoolDirectoryHandle parent, string name);

    void DeleteDirectory(SpoolDirectoryHandle parent, string name);

    bool TryStat(SpoolDirectoryHandle parent, string name, out SpoolFsEntryKind kind);

    IReadOnlyList<string> ListNames(SpoolDirectoryHandle directory, int limit);

    bool DirectoryIsEmpty(SpoolDirectoryHandle directory);

    /// <summary>
    /// Applies the platform private-file policy (Windows DACL / Linux 0600) to an existing
    /// regular file relative to <paramref name="parent"/>. Used for SQLite sidecars that the
    /// engine creates after the exclusive database file exists.
    /// </summary>
    void EnforcePrivateFile(SpoolDirectoryHandle parent, string name);

    /// <summary>Rejects a reparse/symlink on the target and on every ancestor up to the volume root.</summary>
    void RejectReparsePath(string path);
}

internal static class SpoolFilesystemSecurityFactory
{
    /// <summary>
    /// Resolves the platform implementation. Unsupported operating systems throw so that
    /// spool readiness fails instead of running without enforceable isolation.
    /// </summary>
    internal static ISpoolFilesystemSecurity Create()
    {
        if (OperatingSystem.IsWindows())
        {
            return new WindowsSpoolFilesystemSecurity();
        }

        if (OperatingSystem.IsLinux())
        {
            return new LinuxSpoolFilesystemSecurity();
        }

        throw new InvalidOperationException(
            "The submission temp spool is only supported on Windows and Linux.");
    }
}

internal static class SpoolPaths
{
    internal static string TrimTrailingSeparators(string path) =>
        path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

    internal static string Normalize(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new InvalidOperationException("The submission temp spool path is invalid.");
        }

        var full = Path.GetFullPath(path.Trim());
        if (!Path.IsPathFullyQualified(full))
        {
            throw new InvalidOperationException("The submission temp spool path must be absolute.");
        }

        return TrimTrailingSeparators(full);
    }

    internal static void EnsureUnderRoot(string root, string path)
    {
        var normalizedRoot = Normalize(root);
        var normalizedPath = Normalize(path);
        if (normalizedPath.Equals(normalizedRoot, StringComparison.Ordinal))
        {
            return;
        }

        var comparison = OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;
        if (!normalizedPath.StartsWith(normalizedRoot + Path.DirectorySeparatorChar, comparison))
        {
            throw new InvalidOperationException("The submission temp spool path escaped its root.");
        }
    }

    /// <summary>Rejects anything other than a 32-character lowercase hex opaque identifier.</summary>
    internal static bool IsOpaqueName(string? name)
    {
        if (string.IsNullOrEmpty(name) || name.Length != 32)
        {
            return false;
        }

        foreach (var character in name)
        {
            var valid = character is >= '0' and <= '9' || character is >= 'a' and <= 'f';
            if (!valid)
            {
                return false;
            }
        }

        return true;
    }

    internal static void EnsureRelativeName(string name)
    {
        if (string.IsNullOrWhiteSpace(name)
            || name.Contains(Path.DirectorySeparatorChar, StringComparison.Ordinal)
            || name.Contains(Path.AltDirectorySeparatorChar, StringComparison.Ordinal)
            || name.Contains('\0', StringComparison.Ordinal)
            || name is "." or "..")
        {
            throw new InvalidOperationException("The submission temp spool entry name is invalid.");
        }
    }

    internal static IReadOnlyList<string> SplitComponents(string path)
    {
        var normalized = Normalize(path);
        var root = Path.GetPathRoot(normalized) ?? string.Empty;
        var remainder = normalized[root.Length..];
        if (remainder.Length == 0)
        {
            return [];
        }

        return remainder.Split(
            [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar],
            StringSplitOptions.RemoveEmptyEntries);
    }
}
