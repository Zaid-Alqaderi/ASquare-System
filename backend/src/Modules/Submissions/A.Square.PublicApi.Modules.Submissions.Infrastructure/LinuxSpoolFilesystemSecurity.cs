using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32.SafeHandles;

namespace A.Square.PublicApi.Modules.Submissions.Infrastructure;

/// <summary>
/// Linux spool guards. The secured root is opened with <c>O_DIRECTORY|O_NOFOLLOW|O_CLOEXEC</c>
/// and retained as the anchor for <c>openat</c>/<c>mkdirat</c>/<c>unlinkat</c>/<c>fstatat</c>.
/// Ownership, mode, and local-mount checks are positive and fail closed. Native failure never
/// falls back to <see cref="Directory.CreateDirectory"/> or path-based deletion.
/// </summary>
[SupportedOSPlatform("linux")]
internal sealed class LinuxSpoolFilesystemSecurity : ISpoolFilesystemSecurity
{
    private const int OpenReadOnly = 0;
    private const int OpenWriteOnly = 0x1;
    private const int OpenReadWrite = 0x2;
    private const int OpenCreate = 0x40;
    private const int OpenExclusive = 0x80;
    private static readonly int OpenDirectoryFlag = ResolveArchitectureFlag(
        x86Value: 0x10000,
        genericValue: 0x4000);
    private static readonly int OpenNoFollow = ResolveArchitectureFlag(
        x86Value: 0x20000,
        genericValue: 0x8000);
    private const int OpenCloseOnExec = 0x80000;
    private const int AtSymlinkNoFollow = 0x100;
    private const int AtRemovedir = 0x200;
    private const int AtEmptyPath = 0x1000;
    private const uint StatxType = 0x1;
    private const uint StatxMode = 0x2;
    private const uint StatxUid = 0x8;
    private const uint StatxGid = 0x10;
    private const uint StatxBasic = 0x7ff;
    private const uint FileTypeMask = 0xF000;
    private const uint FileTypeDirectory = 0x4000;
    private const uint FileTypeRegular = 0x8000;
    private const uint FileTypeLink = 0xA000;
    private const ushort DirectoryMode = 0b111_000_000;
    private const ushort FileMode = 0b110_000_000;
    private const int ErrnoNoEntry = 2;
    private const int ErrnoExists = 17;
    private const int ErrnoIsDirectory = 21;
    private const int ErrnoNotDirectory = 20;
    private const int ErrnoLoop = 40;
    private const int ErrnoNotImplemented = 38;
    private const byte DirentUnknown = 0;
    private const byte DirentLink = 10;
    private const byte DirentDirectory = 4;
    private const byte DirentRegular = 8;

    private static readonly HashSet<string> LocalFilesystemTypes = new(StringComparer.Ordinal)
    {
        "bcachefs",
        "btrfs",
        "ext2",
        "ext3",
        "ext4",
        "f2fs",
        "jfs",
        "overlay",
        "reiserfs",
        "tmpfs",
        "xfs",
        "zfs",
    };

    static LinuxSpoolFilesystemSecurity()
    {
        Debug.Assert(StatxBuffer.TotalSize == 256);
        Debug.Assert(Marshal.SizeOf<StatxBuffer>() == StatxBuffer.TotalSize);
        Debug.Assert(Marshal.OffsetOf<StatxBuffer>(nameof(StatxBuffer.Mask)).ToInt32() == 0x00);
        Debug.Assert(Marshal.OffsetOf<StatxBuffer>(nameof(StatxBuffer.Uid)).ToInt32() == 0x14);
        Debug.Assert(Marshal.OffsetOf<StatxBuffer>(nameof(StatxBuffer.Gid)).ToInt32() == 0x18);
        Debug.Assert(Marshal.OffsetOf<StatxBuffer>(nameof(StatxBuffer.Mode)).ToInt32() == 0x1c);
        Debug.Assert(Marshal.OffsetOf<StatxBuffer>(nameof(StatxBuffer.MountId)).ToInt32() == 0x90);
        Debug.Assert(Marshal.SizeOf<StatxTimestamp>() == 16);
    }

    private SpoolDirectoryHandle? _root;
    private SpoolDirectoryHandle? _data;
    private bool _disposed;

    public string PlatformIdentity => "linux-openat";

    public SpoolDirectoryHandle Root =>
        _root ?? throw new InvalidOperationException("The submission temp spool root is not bound.");

    public SpoolDirectoryHandle Data =>
        _data ?? throw new InvalidOperationException("The submission temp spool data directory is not bound.");

    public void BindRoot(string path)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var root = SpoolPaths.Normalize(path);
        EnsureLocalMount(root);
        var bound = OpenOrCreateDirectoryWalk(root);
        try
        {
            VerifyDirectoryHandle(bound.Handle, requirePrivate: true);
            var data = TryStat(bound, SqliteSpoolConstants.DataDirectoryName, out var kind) && kind == SpoolFsEntryKind.Directory
                ? OpenDirectory(bound, SqliteSpoolConstants.DataDirectoryName)
                : CreateDirectoryExclusive(bound, SqliteSpoolConstants.DataDirectoryName);
            VerifyDirectoryHandle(data.Handle, requirePrivate: true);
            _root?.Dispose();
            _data?.Dispose();
            _root = bound;
            _data = data;
        }
        catch
        {
            bound.Dispose();
            throw;
        }
    }

    public SpoolDirectoryHandle OpenDirectory(SpoolDirectoryHandle parent, string name)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        SpoolPaths.EnsureRelativeName(name);
        var descriptor = OpenAt(
            parent.Handle,
            name,
            OpenReadOnly | OpenDirectoryFlag | OpenNoFollow | OpenCloseOnExec,
            0);
        var handle = AdoptDescriptor(descriptor);
        try
        {
            VerifyDirectoryHandle(handle, requirePrivate: true);
            return new SpoolDirectoryHandle(handle, Path.Combine(parent.AbsolutePath, name));
        }
        catch
        {
            handle.Dispose();
            throw;
        }
    }

    public SpoolDirectoryHandle CreateDirectoryExclusive(SpoolDirectoryHandle parent, string name)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        SpoolPaths.EnsureRelativeName(name);
        if (MakeDirectoryAt(ToFd(parent.Handle), name, DirectoryMode) != 0)
        {
            ThrowNative("The submission temp spool directory could not be created.");
        }

        var created = OpenDirectory(parent, name);
        try
        {
            if (ChangeMode(ToFd(created.Handle), DirectoryMode) != 0)
            {
                ThrowNative("The submission temp spool directory permissions could not be enforced.");
            }

            VerifyDirectoryHandle(created.Handle, requirePrivate: true);
            return created;
        }
        catch
        {
            try
            {
                DeleteDirectory(parent, name);
            }
            catch (Exception exception) when (exception is IOException or InvalidOperationException)
            {
            }

            created.Dispose();
            throw;
        }
    }

    public SpoolExclusiveFileResult CreateFileExclusive(SpoolDirectoryHandle parent, string name, int bufferSize)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        SpoolPaths.EnsureRelativeName(name);
        var descriptor = OpenAt(
            parent.Handle,
            name,
            OpenWriteOnly | OpenCreate | OpenExclusive | OpenNoFollow | OpenCloseOnExec,
            FileMode);
        var handle = AdoptDescriptor(descriptor);
        try
        {
            VerifyFileHandle(handle);
            var stream = new FileStream(handle, FileAccess.Write, bufferSize, isAsync: false);
            return new SpoolExclusiveFileResult(stream, CreatedByThisAttempt: true);
        }
        catch
        {
            handle.Dispose();
            try
            {
                DeleteFile(parent, name);
            }
            catch (Exception exception) when (exception is IOException or InvalidOperationException)
            {
            }

            throw;
        }
    }

    public FileStream OpenFile(SpoolDirectoryHandle parent, string name, FileAccess access, FileShare share)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _ = share;
        SpoolPaths.EnsureRelativeName(name);
        var flags = access switch
        {
            FileAccess.Read => OpenReadOnly,
            FileAccess.Write => OpenWriteOnly,
            FileAccess.ReadWrite => OpenReadWrite,
            _ => throw new InvalidOperationException("The submission temp spool file access is invalid."),
        };
        var descriptor = OpenAt(
            parent.Handle,
            name,
            flags | OpenNoFollow | OpenCloseOnExec,
            0);
        var handle = AdoptDescriptor(descriptor);
        try
        {
            VerifyFileHandle(handle);
            return new FileStream(handle, access, bufferSize: 1, isAsync: false);
        }
        catch
        {
            handle.Dispose();
            throw;
        }
    }

    public void EnforcePrivateFile(SpoolDirectoryHandle parent, string name)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        SpoolPaths.EnsureRelativeName(name);
        var descriptor = OpenAt(
            parent.Handle,
            name,
            OpenReadWrite | OpenNoFollow | OpenCloseOnExec,
            0);
        var handle = AdoptDescriptor(descriptor);
        try
        {
            if (ChangeMode(ToFd(handle), FileMode) != 0)
            {
                ThrowNative("The submission temp spool file permissions could not be enforced.");
            }

            VerifyFileHandle(handle);
        }
        finally
        {
            handle.Dispose();
        }
    }

    public void DeleteFile(SpoolDirectoryHandle parent, string name)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        SpoolPaths.EnsureRelativeName(name);
        var stat = StatAt(parent.Handle, name, AtSymlinkNoFollow);
        if (IsType(stat.Mode, FileTypeLink) || IsType(stat.Mode, FileTypeDirectory))
        {
            throw new InvalidOperationException(
                "The submission temp spool path must not traverse a symbolic link.");
        }

        if (UnlinkAt(ToFd(parent.Handle), name, 0) != 0)
        {
            var errno = Marshal.GetLastPInvokeError();
            if (errno != ErrnoNoEntry)
            {
                ThrowNative("The submission temp spool file could not be deleted.", errno);
            }
        }
    }

    public void DeleteDirectory(SpoolDirectoryHandle parent, string name)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        SpoolPaths.EnsureRelativeName(name);
        var stat = StatAt(parent.Handle, name, AtSymlinkNoFollow);
        if (IsType(stat.Mode, FileTypeLink) || !IsType(stat.Mode, FileTypeDirectory))
        {
            throw new InvalidOperationException(
                "The submission temp spool path must not traverse a symbolic link.");
        }

        if (UnlinkAt(ToFd(parent.Handle), name, AtRemovedir) != 0)
        {
            ThrowNative("The submission temp spool directory could not be deleted.");
        }
    }

    public bool TryStat(SpoolDirectoryHandle parent, string name, out SpoolFsEntryKind kind)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        SpoolPaths.EnsureRelativeName(name);
        if (!TryStatAt(parent.Handle, name, AtSymlinkNoFollow, out var stat, out var errno))
        {
            if (errno == ErrnoNoEntry)
            {
                kind = SpoolFsEntryKind.Absent;
                return false;
            }

            ThrowNative("The submission temp spool path could not be inspected.", errno);
        }

        if (IsType(stat.Mode, FileTypeLink))
        {
            kind = SpoolFsEntryKind.Other;
            return true;
        }

        if (IsType(stat.Mode, FileTypeDirectory))
        {
            kind = SpoolFsEntryKind.Directory;
            return true;
        }

        if (IsType(stat.Mode, FileTypeRegular))
        {
            kind = SpoolFsEntryKind.File;
            return true;
        }

        kind = SpoolFsEntryKind.Other;
        return true;
    }

    public IReadOnlyList<string> ListNames(SpoolDirectoryHandle directory, int limit)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var names = new List<string>();
        if (Seek(ToFd(directory.Handle), 0, 0) < 0)
        {
            ThrowNative("The submission temp spool directory could not be listed.");
        }

        var buffer = new byte[4096];
        while (names.Count < limit)
        {
            var bytesRead = GetDirectoryEntries(ToFd(directory.Handle), buffer, buffer.Length);
            if (bytesRead == 0)
            {
                break;
            }

            if (bytesRead < 0)
            {
                ThrowNative("The submission temp spool directory could not be listed.");
            }

            var offset = 0;
            while (offset < bytesRead && names.Count < limit)
            {
                var recordLength = BitConverter.ToUInt16(buffer, offset + 16);
                if (recordLength < 19 || offset + recordLength > bytesRead)
                {
                    throw new InvalidOperationException("The submission temp spool directory listing is corrupt.");
                }

                var type = buffer[offset + 18];
                var name = ReadDirectoryName(buffer, offset + 19, recordLength - 19);
                offset += recordLength;
                if (name is "." or "..")
                {
                    continue;
                }

                if (type is DirentLink or DirentUnknown)
                {
                    if (TryStat(directory, name, out var kind) && kind == SpoolFsEntryKind.Other)
                    {
                        throw new InvalidOperationException(
                            "The submission temp spool path must not traverse a symbolic link.");
                    }
                }

                if (type is DirentDirectory or DirentRegular or DirentUnknown or DirentLink)
                {
                    names.Add(name);
                }
            }
        }

        return names;
    }

    public bool DirectoryIsEmpty(SpoolDirectoryHandle directory)
    {
        var names = ListNames(directory, 1);
        return names.Count == 0;
    }

    internal LinuxSpoolHandleStat ReadHandleStat(SafeFileHandle handle) => StatHandle(handle).ToSnapshot();

    internal LinuxSpoolHandleStat ReadPathStat(SpoolDirectoryHandle parent, string name) =>
        StatAt(parent.Handle, name, AtSymlinkNoFollow).ToSnapshot();

    public void RejectReparsePath(string path)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        using var walk = OpenExistingDirectoryWalk(SpoolPaths.Normalize(path));
        VerifyDirectoryHandle(walk.Handle, requirePrivate: false);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _data?.Dispose();
        _root?.Dispose();
        _data = null;
        _root = null;
    }

    private SpoolDirectoryHandle OpenOrCreateDirectoryWalk(string path)
    {
        var components = SpoolPaths.SplitComponents(path);
        var current = AdoptDescriptor(
            Open("/", OpenReadOnly | OpenDirectoryFlag | OpenNoFollow | OpenCloseOnExec, 0));
        try
        {
            VerifyDirectoryHandle(current, requirePrivate: false);
            for (var index = 0; index < components.Count; index++)
            {
                var name = components[index];
                var isFinal = index == components.Count - 1;
                SafeFileHandle next;
                if (isFinal)
                {
                    if (TryOpenAt(
                            current,
                            name,
                            OpenReadOnly | OpenDirectoryFlag | OpenNoFollow | OpenCloseOnExec,
                            out var existing))
                    {
                        next = existing!;
                    }
                    else
                    {
                        var created = MakeDirectoryAt(ToFd(current), name, DirectoryMode) == 0;
                        if (!created)
                        {
                            var errno = Marshal.GetLastPInvokeError();
                            if (errno != ErrnoExists)
                            {
                                ThrowNative("The submission temp spool directory could not be created.", errno);
                            }
                        }

                        next = AdoptDescriptor(
                            OpenAt(
                                current,
                                name,
                                OpenReadOnly | OpenDirectoryFlag | OpenNoFollow | OpenCloseOnExec,
                                0));
                        if (created && ChangeMode(ToFd(next), DirectoryMode) != 0)
                        {
                            ThrowNative("The submission temp spool directory permissions could not be enforced.");
                        }
                    }
                }
                else
                {
                    next = AdoptDescriptor(
                        OpenAt(
                            current,
                            name,
                            OpenReadOnly | OpenDirectoryFlag | OpenNoFollow | OpenCloseOnExec,
                            0));
                }

                current.Dispose();
                current = next;
                if (isFinal)
                {
                    VerifyDirectoryHandle(current, requirePrivate: true);
                }
                else
                {
                    VerifyDirectoryHandle(current, requirePrivate: false);
                }
            }

            return new SpoolDirectoryHandle(current, path);
        }
        catch
        {
            current.Dispose();
            throw;
        }
    }

    private SpoolDirectoryHandle OpenExistingDirectoryWalk(string path)
    {
        var components = SpoolPaths.SplitComponents(path);
        var current = AdoptDescriptor(
            Open("/", OpenReadOnly | OpenDirectoryFlag | OpenNoFollow | OpenCloseOnExec, 0));
        try
        {
            foreach (var name in components)
            {
                var next = AdoptDescriptor(
                    OpenAt(
                        current,
                        name,
                        OpenReadOnly | OpenDirectoryFlag | OpenNoFollow | OpenCloseOnExec,
                        0));
                current.Dispose();
                current = next;
            }

            return new SpoolDirectoryHandle(current, path);
        }
        catch
        {
            current.Dispose();
            throw;
        }
    }

    private static void VerifyDirectoryHandle(SafeFileHandle handle, bool requirePrivate)
    {
        var stat = StatHandle(handle);
        if (IsType(stat.Mode, FileTypeLink) || !IsType(stat.Mode, FileTypeDirectory))
        {
            throw new InvalidOperationException(
                "The submission temp spool path must not traverse a symbolic link.");
        }

        if (!requirePrivate)
        {
            return;
        }

        if ((stat.Mode & 0xFFF) != DirectoryMode)
        {
            throw new InvalidOperationException(
                "The submission temp spool directory permissions could not be enforced.");
        }

        VerifyOwner(stat);
    }

    private static void VerifyFileHandle(SafeFileHandle handle)
    {
        var stat = StatHandle(handle);
        if (IsType(stat.Mode, FileTypeLink) || !IsType(stat.Mode, FileTypeRegular))
        {
            throw new InvalidOperationException(
                "The submission temp spool file must not be a symbolic link.");
        }

        if ((stat.Mode & 0xFFF) != FileMode)
        {
            throw new InvalidOperationException(
                "The submission temp spool file permissions could not be enforced.");
        }

        VerifyOwner(stat);
    }

    private static void VerifyOwner(StatxBuffer stat)
    {
        var uid = GetEffectiveUserId();
        var gid = GetEffectiveGroupId();
        if (stat.Uid != uid)
        {
            throw new InvalidOperationException(
                "The submission temp spool path must be owned by the current process identity.");
        }

        if (stat.Gid != gid && stat.Gid != uid)
        {
            throw new InvalidOperationException(
                "The submission temp spool group ownership is not approved for this process.");
        }
    }

    private static bool IsType(ushort mode, uint type) => (mode & FileTypeMask) == type;

    private static int ResolveArchitectureFlag(int x86Value, int genericValue) =>
        RuntimeInformation.ProcessArchitecture switch
        {
            Architecture.X86 or Architecture.X64 => x86Value,
            Architecture.Arm or Architecture.Arm64 => genericValue,
            _ => throw new PlatformNotSupportedException(
                "The submission temp spool does not have verified open flags for this Linux architecture."),
        };

    private static SafeFileHandle AdoptDescriptor(int descriptor)
    {
        if (descriptor < 0)
        {
            ThrowNative("The submission temp spool path could not be opened.");
        }

        return new SafeFileHandle((IntPtr)descriptor, ownsHandle: true);
    }

    private static int ToFd(SafeFileHandle handle) => handle.DangerousGetHandle().ToInt32();

    private static int OpenAt(SafeFileHandle parent, string name, int flags, int mode)
    {
        var descriptor = OpenAt(ToFd(parent), name, flags, mode);
        if (descriptor < 0)
        {
            ThrowNative("The submission temp spool path could not be opened.");
        }

        return descriptor;
    }

    private static bool TryOpenAt(SafeFileHandle parent, string name, int flags, out SafeFileHandle? handle)
    {
        var descriptor = OpenAt(ToFd(parent), name, flags, 0);
        if (descriptor >= 0)
        {
            handle = new SafeFileHandle((IntPtr)descriptor, ownsHandle: true);
            return true;
        }

        var errno = Marshal.GetLastPInvokeError();
        if (errno is ErrnoNoEntry or ErrnoNotDirectory)
        {
            handle = null;
            return false;
        }

        ThrowNative("The submission temp spool path could not be opened.", errno);
        handle = null;
        return false;
    }

    private static StatxBuffer StatHandle(SafeFileHandle handle)
        => StatAt(handle, string.Empty, AtEmptyPath | AtSymlinkNoFollow);

    private static StatxBuffer StatAt(SafeFileHandle parent, string name, int flags)
    {
        if (!TryStatAt(parent, name, flags, out var buffer, out var errno))
        {
            if (errno == ErrnoNotImplemented)
            {
                throw new InvalidOperationException(
                    "The submission temp spool requires the Linux statx syscall.");
            }

            ThrowNative("The submission temp spool path could not be inspected.", errno);
        }

        return buffer;
    }

    private static bool TryStatAt(
        SafeFileHandle parent,
        string name,
        int flags,
        out StatxBuffer buffer,
        out int errno)
    {
        buffer = new StatxBuffer();
        if (Statx(ToFd(parent), name, flags, StatxBasic, ref buffer) != 0)
        {
            errno = Marshal.GetLastPInvokeError();
            return false;
        }

        if ((buffer.Mask & (StatxType | StatxMode | StatxUid | StatxGid))
            != (StatxType | StatxMode | StatxUid | StatxGid))
        {
            errno = ErrnoNotImplemented;
            return false;
        }

        errno = 0;
        return true;
    }

    private static void EnsureLocalMount(string path)
    {
        string[] lines;
        try
        {
            lines = File.ReadAllLines("/proc/self/mountinfo");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            try
            {
                lines = File.ReadAllLines("/proc/self/mounts");
            }
            catch (Exception inner) when (inner is IOException or UnauthorizedAccessException)
            {
                throw new InvalidOperationException(
                    "The submission temp spool mount could not be verified.",
                    exception);
            }
        }

        var bestMountPoint = string.Empty;
        var bestType = string.Empty;
        foreach (var line in lines)
        {
            if (!TryParseMount(line, out var mountPoint, out var type))
            {
                continue;
            }

            var matches = path.Equals(mountPoint, StringComparison.Ordinal)
                || mountPoint == "/"
                || path.StartsWith(mountPoint + "/", StringComparison.Ordinal);
            if (matches && mountPoint.Length >= bestMountPoint.Length)
            {
                bestMountPoint = mountPoint;
                bestType = type;
            }
        }

        if (bestMountPoint.Length == 0 || !LocalFilesystemTypes.Contains(bestType))
        {
            throw new InvalidOperationException(
                "The submission temp spool root must be on a verified local filesystem.");
        }
    }

    private static bool TryParseMount(string line, out string mountPoint, out string type)
    {
        mountPoint = string.Empty;
        type = string.Empty;
        var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length >= 9 && parts.Contains("-"))
        {
            // mountinfo: (0)id (1)parent (2)dev (3)root (4)mountPoint ... - (fsType) ...
            mountPoint = UnescapeMount(parts[4]);
            var separator = Array.IndexOf(parts, "-");
            if (separator < 0 || separator + 1 >= parts.Length)
            {
                return false;
            }

            type = parts[separator + 1];
            return mountPoint.Length > 0 && type.Length > 0;
        }

        if (parts.Length >= 3)
        {
            mountPoint = UnescapeMount(parts[1]);
            type = parts[2];
            return mountPoint.Length > 0 && type.Length > 0;
        }

        return false;
    }

    private static string UnescapeMount(string value)
    {
        var unescaped = SpoolPaths.TrimTrailingSeparators(
            value.Replace("\\040", " ", StringComparison.Ordinal)
                .Replace("\\011", "\t", StringComparison.Ordinal)
                .Replace("\\012", "\n", StringComparison.Ordinal)
                .Replace("\\134", "\\", StringComparison.Ordinal));
        return unescaped.Length == 0 ? "/" : unescaped;
    }

    private static string ReadDirectoryName(byte[] buffer, int offset, int maxLength)
    {
        var length = 0;
        while (length < maxLength && buffer[offset + length] != 0)
        {
            length++;
        }

        return System.Text.Encoding.UTF8.GetString(buffer, offset, length);
    }

    private static void ThrowNative(string message, int? errno = null)
    {
        var code = errno ?? Marshal.GetLastPInvokeError();
        if (code is ErrnoNotImplemented or ErrnoLoop)
        {
            throw new InvalidOperationException(message);
        }

        throw new IOException(message, code);
    }

    [StructLayout(LayoutKind.Explicit, Size = StatxBuffer.TotalSize)]
    private struct StatxBuffer
    {
        internal const int TotalSize = 256;

        [FieldOffset(0x00)] public uint Mask;
        [FieldOffset(0x04)] public uint BlockSize;
        [FieldOffset(0x08)] public ulong Attributes;
        [FieldOffset(0x10)] public uint Nlink;
        [FieldOffset(0x14)] public uint Uid;
        [FieldOffset(0x18)] public uint Gid;
        [FieldOffset(0x1c)] public ushort Mode;
        [FieldOffset(0x1e)] public ushort Spare0;
        [FieldOffset(0x20)] public ulong Ino;
        [FieldOffset(0x28)] public ulong Size;
        [FieldOffset(0x30)] public ulong Blocks;
        [FieldOffset(0x38)] public ulong AttributesMask;
        [FieldOffset(0x40)] public StatxTimestamp AccessTime;
        [FieldOffset(0x50)] public StatxTimestamp CreationTime;
        [FieldOffset(0x60)] public StatxTimestamp StatusChangeTime;
        [FieldOffset(0x70)] public StatxTimestamp ModificationTime;
        [FieldOffset(0x80)] public uint RdevMajor;
        [FieldOffset(0x84)] public uint RdevMinor;
        [FieldOffset(0x88)] public uint DevMajor;
        [FieldOffset(0x8c)] public uint DevMinor;
        [FieldOffset(0x90)] public ulong MountId;
        [FieldOffset(0x98)] public uint DioMemAlign;
        [FieldOffset(0x9c)] public uint DioOffsetAlign;

        internal LinuxSpoolHandleStat ToSnapshot() =>
            new(Uid, Gid, Mode, MountId);
    }

    internal readonly record struct LinuxSpoolHandleStat(uint Uid, uint Gid, ushort Mode, ulong MountId);

    [StructLayout(LayoutKind.Sequential)]
    private struct StatxTimestamp
    {
        public long Seconds;
        public uint Nanoseconds;
        public int Reserved;
    }

    [DllImport("libc", EntryPoint = "open", SetLastError = true, CharSet = CharSet.Ansi)]
    private static extern int Open(string path, int flags, int mode);

    [DllImport("libc", EntryPoint = "openat", SetLastError = true, CharSet = CharSet.Ansi)]
    private static extern int OpenAt(int directory, string name, int flags, int mode);

    [DllImport("libc", EntryPoint = "mkdirat", SetLastError = true, CharSet = CharSet.Ansi)]
    private static extern int MakeDirectoryAt(int directory, string name, int mode);

    [DllImport("libc", EntryPoint = "unlinkat", SetLastError = true, CharSet = CharSet.Ansi)]
    private static extern int UnlinkAt(int directory, string name, int flags);

    [DllImport("libc", EntryPoint = "fchmod", SetLastError = true)]
    private static extern int ChangeMode(int descriptor, int mode);

    [DllImport("libc", EntryPoint = "lseek", SetLastError = true)]
    private static extern long Seek(int descriptor, long offset, int whence);

    [DllImport("libc", EntryPoint = "statx", SetLastError = true, CharSet = CharSet.Ansi)]
    private static extern int Statx(int directory, string name, int flags, uint mask, ref StatxBuffer buffer);

    [DllImport("libc", EntryPoint = "geteuid", SetLastError = false)]
    private static extern uint GetEffectiveUserId();

    [DllImport("libc", EntryPoint = "getegid", SetLastError = false)]
    private static extern uint GetEffectiveGroupId();

    [DllImport("libc", EntryPoint = "getdents64", SetLastError = true)]
    private static extern int GetDirectoryEntries(int descriptor, byte[] buffer, int count);
}
