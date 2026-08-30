using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace A.Square.PublicApi.Modules.Submissions.Infrastructure;

/// <summary>
/// Per-slot advisory locks over one fixed-size registry file under the spool root. Slot
/// <c>n</c> maps to byte <c>n</c>, so the registry is sized to the tracked-spool ceiling.
/// Every acquisition opens its own file description, which makes the lock conflict both
/// across processes and between concurrent sessions inside this process. The kernel drops
/// the lock when the handle closes, including abnormal process exit.
/// </summary>
internal sealed class SpoolOsLockRegistry
{
    internal const int ProbeByteOffsetMarker = -1;

    private readonly ISpoolFilesystemSecurity _security;
    private readonly string _path;
    private readonly int _slotCount;

    internal SpoolOsLockRegistry(ISpoolFilesystemSecurity security, string path, int slotCount)
    {
        _security = security ?? throw new ArgumentNullException(nameof(security));
        _path = SpoolPaths.Normalize(path);
        _slotCount = slotCount > 0
            ? slotCount
            : throw new InvalidOperationException("The submission temp spool slot count must be positive.");
    }

    internal string Path => _path;

    internal int SlotCount => _slotCount;

    internal void EnsureRegistryFile()
    {
        var name = SqliteSpoolConstants.LockRegistryFileName;
        var requiredLength = checked(_slotCount + 1);
        if (_security.TryStat(_security.Root, name, out var kind))
        {
            if (kind != SpoolFsEntryKind.File)
            {
                throw new InvalidOperationException(
                    "The submission temp spool lock registry must be a regular file.");
            }

            using var existing = _security.OpenFile(
                _security.Root,
                name,
                FileAccess.ReadWrite,
                FileShare.ReadWrite);
            if (existing.Length < requiredLength)
            {
                existing.SetLength(requiredLength);
                existing.Flush(flushToDisk: true);
            }

            return;
        }

        var created = _security.CreateFileExclusive(_security.Root, name, bufferSize: 1);
        using (created.Stream)
        {
            created.Stream.SetLength(requiredLength);
            created.Stream.Flush(flushToDisk: true);
        }
    }

    internal void VerifyOfdLockSupport()
    {
        if (!OperatingSystem.IsLinux())
        {
            return;
        }

        SpoolByteRangeLock.VerifyLinuxOfdProbe(_security, _slotCount);
    }

    /// <summary>
    /// Attempts to take the exclusive byte lock for <paramref name="slot"/>, retrying until
    /// <paramref name="timeout"/> elapses. Returns <c>null</c> when another owner holds it.
    /// </summary>
    internal SpoolSlotLock? TryAcquire(int slot, TimeSpan timeout, TimeProvider timeProvider, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        if (slot < 0 || slot >= _slotCount)
        {
            throw new InvalidOperationException("The submission temp spool lock slot is out of range.");
        }

        // Wall-clock deadline: OS lock waits must not depend on injectable business clocks
        // (test MutableTimeProvider does not advance during Thread.Sleep).
        var deadline = DateTimeOffset.UtcNow + (timeout > TimeSpan.Zero ? timeout : TimeSpan.FromSeconds(1));
        var delay = TimeSpan.FromMilliseconds(10);
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var handle = TryLockOnce(slot);
            if (handle is not null)
            {
                return handle;
            }

            if (DateTimeOffset.UtcNow >= deadline)
            {
                return null;
            }

            Thread.Sleep(delay);
            if (delay < TimeSpan.FromMilliseconds(100))
            {
                delay += TimeSpan.FromMilliseconds(10);
            }
        }
    }

    private SpoolSlotLock? TryLockOnce(int slot)
    {
        FileStream stream;
        try
        {
            stream = _security.OpenFile(
                _security.Root,
                SqliteSpoolConstants.LockRegistryFileName,
                FileAccess.ReadWrite,
                FileShare.ReadWrite);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }

        try
        {
            if (SpoolByteRangeLock.TryLock(stream.SafeFileHandle, slot, deadlineUtc: DateTimeOffset.UtcNow.AddSeconds(1)))
            {
                return new SpoolSlotLock(stream, slot);
            }

            stream.Dispose();
            return null;
        }
        catch
        {
            stream.Dispose();
            throw;
        }
    }
}

internal sealed class SpoolSlotLock : IDisposable
{
    private readonly FileStream _stream;
    private bool _disposed;

    internal SpoolSlotLock(FileStream stream, int slot)
    {
        _stream = stream;
        Slot = slot;
    }

    internal int Slot { get; }

    internal SafeFileHandle FileHandle => _stream.SafeFileHandle;

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        try
        {
            SpoolByteRangeLock.TryUnlock(_stream.SafeFileHandle, Slot);
        }
        catch (Exception exception) when (exception is IOException or InvalidOperationException)
        {
            // Closing the handle below releases the kernel lock regardless.
        }

        _stream.Dispose();
    }
}

internal static class SpoolByteRangeLock
{
    private const int FcntlOfdSetLock = 37;
    private const short WriteLock = 1;
    private const short Unlock = 2;
    private const short SeekSet = 0;
    private const int ErrnoInterrupted = 4;
    private const int ErrnoBadFileNumber = 9;
    private const int ErrnoTryAgain = 11;
    private const int ErrnoAccessDenied = 13;
    private const int ErrnoInvalidArgument = 22;
    private const int ErrnoNotImplemented = 38;

    private static bool _ofdUnavailable;

    internal delegate int LinuxFcntlHook(int descriptor, int command, ref Flock record);

    internal static LinuxFcntlHook? LinuxFcntlOverride { get; set; }

    internal static void ResetLinuxTestHooks()
    {
        LinuxFcntlOverride = null;
        _ofdUnavailable = false;
    }

    internal static bool TryLock(SafeFileHandle handle, int slot, DateTimeOffset? deadlineUtc = null)
    {
        if (OperatingSystem.IsWindows())
        {
            return WindowsByteRangeLock.TryLock(handle, slot, exclusive: true);
        }

        if (OperatingSystem.IsLinux())
        {
            return TryLinuxOfdLock(handle, slot, WriteLock, deadlineUtc ?? DateTimeOffset.UtcNow.AddSeconds(1));
        }

        throw new InvalidOperationException(
            "The submission temp spool lock registry is only supported on Windows and Linux.");
    }

    internal static void TryUnlock(SafeFileHandle handle, int slot)
    {
        if (OperatingSystem.IsWindows())
        {
            _ = WindowsByteRangeLock.TryLock(handle, slot, exclusive: false);
            return;
        }

        if (OperatingSystem.IsLinux())
        {
            _ = TryLinuxOfdLock(handle, slot, Unlock, DateTimeOffset.UtcNow.AddSeconds(1));
        }
    }

    internal static void VerifyLinuxOfdProbe(ISpoolFilesystemSecurity security, int slotCount)
    {
        if (_ofdUnavailable)
        {
            throw new InvalidOperationException(
                "The submission temp spool requires open file description locks.");
        }

        var probeOffset = slotCount;
        using var first = security.OpenFile(
            security.Root,
            SqliteSpoolConstants.LockRegistryFileName,
            FileAccess.ReadWrite,
            FileShare.ReadWrite);
        using var second = security.OpenFile(
            security.Root,
            SqliteSpoolConstants.LockRegistryFileName,
            FileAccess.ReadWrite,
            FileShare.ReadWrite);
        if (!TryLinuxOfdLock(first.SafeFileHandle, probeOffset, WriteLock, DateTimeOffset.UtcNow.AddSeconds(1)))
        {
            throw new InvalidOperationException(
                "The submission temp spool OFD lock probe could not acquire the probe byte.");
        }

        if (TryLinuxOfdLock(second.SafeFileHandle, probeOffset, WriteLock, DateTimeOffset.UtcNow.AddSeconds(1)))
        {
            throw new InvalidOperationException(
                "The submission temp spool OFD lock probe did not observe cross-handle contention.");
        }

        if (!TryLinuxOfdLock(first.SafeFileHandle, probeOffset, Unlock, DateTimeOffset.UtcNow.AddSeconds(1)))
        {
            throw new InvalidOperationException(
                "The submission temp spool OFD lock probe could not release the probe byte.");
        }

        first.Dispose();
        if (!TryLinuxOfdLock(second.SafeFileHandle, probeOffset, WriteLock, DateTimeOffset.UtcNow.AddSeconds(1)))
        {
            throw new InvalidOperationException(
                "The submission temp spool OFD lock probe could not acquire after release.");
        }

        if (!TryLinuxOfdLock(second.SafeFileHandle, probeOffset, Unlock, DateTimeOffset.UtcNow.AddSeconds(1)))
        {
            throw new InvalidOperationException(
                "The submission temp spool OFD lock probe could not release the second handle.");
        }
    }

    /// <summary>
    /// Uses open file description locks so the lock follows the handle rather than the
    /// process, which keeps sibling sessions in one process mutually exclusive.
    /// </summary>
    private static bool TryLinuxOfdLock(
        SafeFileHandle handle,
        int slot,
        short type,
        DateTimeOffset deadlineUtc)
    {
        if (_ofdUnavailable)
        {
            throw new InvalidOperationException(
                "The submission temp spool requires open file description locks.");
        }

        var descriptor = handle.DangerousGetHandle().ToInt32();
        var record = new Flock
        {
            Type = type,
            Whence = SeekSet,
            Start = slot,
            Length = 1,
            ProcessId = 0,
        };

        while (true)
        {
            int result;
            try
            {
                result = LinuxFcntlOverride?.Invoke(descriptor, FcntlOfdSetLock, ref record)
                    ?? Fcntl(descriptor, FcntlOfdSetLock, ref record);
            }
            catch (Exception exception) when (exception is DllNotFoundException or EntryPointNotFoundException)
            {
                _ofdUnavailable = true;
                throw new InvalidOperationException(
                    "The submission temp spool requires open file description locks.",
                    exception);
            }

            if (result == 0)
            {
                return true;
            }

            var errno = Marshal.GetLastPInvokeError();
            if (errno is ErrnoTryAgain or ErrnoAccessDenied)
            {
                return false;
            }

            if (errno == ErrnoInterrupted)
            {
                if (DateTimeOffset.UtcNow >= deadlineUtc)
                {
                    return false;
                }

                Thread.Sleep(TimeSpan.FromMilliseconds(1));
                continue;
            }

            if (errno is ErrnoInvalidArgument or ErrnoNotImplemented or ErrnoBadFileNumber)
            {
                _ofdUnavailable = true;
                throw new InvalidOperationException(
                    "The submission temp spool requires open file description locks.");
            }

            _ofdUnavailable = true;
            throw new InvalidOperationException(
                "The submission temp spool requires open file description locks.");
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct Flock
    {
        public short Type;
        public short Whence;
        public long Start;
        public long Length;
        public int ProcessId;
    }

    [DllImport("libc", EntryPoint = "fcntl", SetLastError = true)]
    private static extern int Fcntl(int descriptor, int command, ref Flock record);
}

[System.Runtime.Versioning.SupportedOSPlatform("windows")]
internal static class WindowsByteRangeLock
{
    private const int LockfileFailImmediately = 0x1;
    private const int LockfileExclusiveLock = 0x2;

    internal static bool TryLock(SafeFileHandle handle, int slot, bool exclusive)
    {
        var overlapped = new NativeOverlapped
        {
            OffsetLow = slot,
            OffsetHigh = 0,
        };

        if (exclusive)
        {
            return LockFileEx(
                handle,
                LockfileExclusiveLock | LockfileFailImmediately,
                0,
                1,
                0,
                ref overlapped);
        }

        return UnlockFileEx(handle, 0, 1, 0, ref overlapped);
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool LockFileEx(
        SafeFileHandle handle,
        int flags,
        int reserved,
        int countLow,
        int countHigh,
        ref NativeOverlapped overlapped);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnlockFileEx(
        SafeFileHandle handle,
        int reserved,
        int countLow,
        int countHigh,
        ref NativeOverlapped overlapped);
}
