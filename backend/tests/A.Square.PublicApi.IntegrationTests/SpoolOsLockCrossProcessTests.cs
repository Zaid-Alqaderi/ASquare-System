using System.Diagnostics;
using System.Runtime.InteropServices;
using A.Square.PublicApi.Modules.Submissions.Infrastructure;

namespace A.Square.PublicApi.IntegrationTests;

/// <summary>
/// Exit codes for <c>A.Square.PublicApi.SpoolLockChildHelper</c>.
/// </summary>
internal static class SpoolOsLockChildExitCodes
{
    internal const int Success = 0;
    internal const int FailedLock = 2;
    internal const int BootstrapFailure = 3;
}

internal static class SpoolOsLockChildProtocol
{
    internal static void AssertFailedLockAttempt(int exitCode, string? readyMarker)
    {
        Assert.Equal("failed", readyMarker);
        Assert.Equal(SpoolOsLockChildExitCodes.FailedLock, exitCode);
    }

    internal static void AssertRejectsFailedMarkerWithZeroExit(string readyMarker, int exitCode)
    {
        var rejected = false;
        try
        {
            AssertFailedLockAttempt(exitCode, readyMarker);
        }
        catch (Xunit.Sdk.XunitException)
        {
            rejected = true;
        }

        Assert.True(
            rejected,
            "A child that writes 'failed' but exits zero must be rejected by the parent protocol.");
    }
}

public sealed class SpoolOsLockCrossProcessTests
{
    [Fact]
    public void Cross_process_slot_lock_excludes_then_recovers_after_crash()
    {
        using var fixture = LedgerFixture.Create("xproc");
        var ready = Path.Combine(Path.GetTempPath(), $"asq-ready-{Guid.NewGuid():N}");
        var release = Path.Combine(Path.GetTempPath(), $"asq-release-{Guid.NewGuid():N}");
        using var child = StartChild(fixture.Settings.Root, slot: 0, ready, release, mode: "hold");

        WaitReady(child, ready, "held");

        Assert.Null(fixture.Ledger.Locks.TryAcquire(
            0,
            TimeSpan.FromMilliseconds(200),
            TimeProvider.System,
            CancellationToken.None));

        child.Kill(entireProcessTree: true);
        Assert.True(child.WaitForExit(10_000), "Child process did not exit after kill.");
        Assert.NotEqual(0, child.ExitCode);

        using var recovered = fixture.Ledger.Locks.TryAcquire(
            0,
            TimeSpan.FromSeconds(5),
            TimeProvider.System,
            CancellationToken.None);
        Assert.NotNull(recovered);
        AssertNonInheritable(recovered);
    }

    [Fact]
    public void Clean_child_exit_is_zero_after_release_signal()
    {
        using var fixture = LedgerFixture.Create("xproc-clean");
        var ready = Path.Combine(Path.GetTempPath(), $"asq-ready-{Guid.NewGuid():N}");
        var release = Path.Combine(Path.GetTempPath(), $"asq-release-{Guid.NewGuid():N}");
        using var child = StartChild(fixture.Settings.Root, slot: 2, ready, release, mode: "hold");
        WaitReady(child, ready, "held");
        File.WriteAllText(release, "go");
        Assert.True(child.WaitForExit(10_000), "Child process did not exit cleanly.");
        Assert.Equal(SpoolOsLockChildExitCodes.Success, child.ExitCode);
    }

    [Fact]
    public void Failed_child_lock_attempt_exits_nonzero()
    {
        using var fixture = LedgerFixture.Create("xproc-fail");
        using var held = fixture.Ledger.Locks.TryAcquire(3, TimeSpan.FromSeconds(1), TimeProvider.System, CancellationToken.None);
        Assert.NotNull(held);
        var ready = Path.Combine(Path.GetTempPath(), $"asq-ready-{Guid.NewGuid():N}");
        var release = Path.Combine(Path.GetTempPath(), $"asq-release-{Guid.NewGuid():N}");
        using var child = StartChild(fixture.Settings.Root, slot: 3, ready, release, mode: "hold");
        Assert.True(child.WaitForExit(10_000), "Child process did not exit.");
        Assert.True(File.Exists(ready), "Child must emit the failed protocol marker.");
        var marker = File.ReadAllText(ready);
        SpoolOsLockChildProtocol.AssertFailedLockAttempt(child.ExitCode, marker);
        _ = child.StandardOutput.ReadToEnd();
        _ = child.StandardError.ReadToEnd();
    }

    [Fact]
    public void Unknown_child_mode_exits_bootstrap_failure_without_acquiring_lock()
    {
        using var fixture = LedgerFixture.Create("xproc-unknown");
        using var held = fixture.Ledger.Locks.TryAcquire(5, TimeSpan.FromSeconds(1), TimeProvider.System, CancellationToken.None);
        Assert.NotNull(held);
        var ready = Path.Combine(Path.GetTempPath(), $"asq-ready-{Guid.NewGuid():N}");
        var release = Path.Combine(Path.GetTempPath(), $"asq-release-{Guid.NewGuid():N}");
        using var child = StartChild(fixture.Settings.Root, slot: 5, ready, release, mode: "unknown-mode");
        Assert.True(child.WaitForExit(10_000), "Child process did not exit.");
        Assert.Equal(SpoolOsLockChildExitCodes.BootstrapFailure, child.ExitCode);
        Assert.False(File.Exists(ready), "Unknown mode must not emit the lock protocol marker.");
        Assert.Null(fixture.Ledger.Locks.TryAcquire(
            5,
            TimeSpan.FromMilliseconds(200),
            TimeProvider.System,
            CancellationToken.None));
    }

    [Fact]
    public void Parent_rejects_failed_marker_with_zero_exit()
    {
        SpoolOsLockChildProtocol.AssertRejectsFailedMarkerWithZeroExit("failed", exitCode: 0);
    }

    [Fact]
    public void Slot_reuse_is_blocked_until_the_owner_handle_closes()
    {
        using var fixture = LedgerFixture.Create("reuse");
        var first = fixture.Ledger.Locks.TryAcquire(1, TimeSpan.FromSeconds(1), TimeProvider.System, CancellationToken.None);
        Assert.NotNull(first);
        Assert.Null(fixture.Ledger.Locks.TryAcquire(1, TimeSpan.FromMilliseconds(150), TimeProvider.System, CancellationToken.None));
        first.Dispose();
        using var second = fixture.Ledger.Locks.TryAcquire(1, TimeSpan.FromSeconds(1), TimeProvider.System, CancellationToken.None);
        Assert.NotNull(second);
        AssertNonInheritable(second);
    }

    private static Process StartChild(string root, int slot, string ready, string release, string mode)
    {
        var helperDll = Path.Combine(
            AppContext.BaseDirectory,
            "SpoolLockChildHelper",
            "A.Square.PublicApi.SpoolLockChildHelper.dll");
        Assert.True(File.Exists(helperDll), $"Missing spool lock child helper at {helperDll}");
        var start = new ProcessStartInfo("dotnet")
        {
            ArgumentList = { "exec", helperDll, mode, root, slot.ToString(), ready, release },
            UseShellExecute = false,
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            CreateNoWindow = true,
        };
        var process = Process.Start(start);
        Assert.NotNull(process);
        return process;
    }

    private static void WaitReady(Process child, string readyPath, string expected)
    {
        var deadline = DateTime.UtcNow.AddSeconds(20);
        while (DateTime.UtcNow < deadline)
        {
            try
            {
                if (File.Exists(readyPath))
                {
                    using var stream = new FileStream(
                        readyPath,
                        FileMode.Open,
                        FileAccess.Read,
                        FileShare.ReadWrite | FileShare.Delete);
                    using var reader = new StreamReader(stream);
                    if (reader.ReadToEnd() == expected)
                    {
                        return;
                    }
                }
            }
            catch (IOException)
            {
            }

            if (child.HasExited)
            {
                break;
            }

            Thread.Sleep(25);
        }

        throw new TimeoutException(
            $"Child lock helper did not become {expected}. ExitCode={child.ExitCode} stderr={child.StandardError.ReadToEnd()}");
    }

    private static void AssertNonInheritable(SpoolSlotLock slotLock)
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.True(GetHandleInformation(slotLock.FileHandle.DangerousGetHandle(), out var flags));
            Assert.Equal(0u, flags & 0x1);
            return;
        }

        if (OperatingSystem.IsLinux())
        {
            var fdFlags = FcntlGetFd(slotLock.FileHandle.DangerousGetHandle().ToInt32());
            Assert.True((fdFlags & 1) != 0, "Linux spool lock handles must be close-on-exec.");
        }
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetHandleInformation(IntPtr handle, out uint flags);

    [DllImport("libc", EntryPoint = "fcntl", SetLastError = true)]
    private static extern int FcntlGetFd(int fd, int command = 1);
}
