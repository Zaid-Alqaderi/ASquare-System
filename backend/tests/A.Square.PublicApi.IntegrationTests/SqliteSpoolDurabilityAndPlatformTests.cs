using System.Security.AccessControl;
using System.Security.Principal;
using System.Runtime.Versioning;
using System.Diagnostics;
using A.Square.PublicApi.Modules.Submissions.Application;
using A.Square.PublicApi.Modules.Submissions.Infrastructure;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace A.Square.PublicApi.IntegrationTests;

public sealed class SqliteSpoolDurabilityTests
{
    [Fact]
    public void Restart_recovers_every_durable_file_state_and_recomputes_capacity()
    {
        using var fixture = LedgerFixture.Create("restart");
        var spool = fixture.Ledger.ReserveSpool(SubmissionRouteKind.ServiceRequest, CancellationToken.None);
        Assert.True(fixture.Ledger.TransitionToLive(spool.SpoolId, spool.RowVersion, CancellationToken.None));
        var reserved = fixture.Ledger.ReserveFile(spool.SpoolId, CancellationToken.None);
        var writing = fixture.Ledger.ReserveFile(spool.SpoolId, CancellationToken.None);
        fixture.Ledger.MarkFileWriting(writing.FileId, CancellationToken.None);
        var closed = fixture.Ledger.ReserveFile(spool.SpoolId, CancellationToken.None);
        fixture.Ledger.MarkFileWriting(closed.FileId, CancellationToken.None);
        fixture.Ledger.MarkFileClosed(closed.FileId, 37, CancellationToken.None);

        fixture.Restart();

        Assert.Equal(
            [SpoolFileStates.Reserved, SpoolFileStates.Writing, SpoolFileStates.Closed],
            fixture.Ledger.ListFiles(spool.SpoolId, 10, CancellationToken.None).Select(file => file.State));
        Assert.Equal(new SpoolLedgerIntegrity(1, 3, 4, spool.ReservedBytes),
            fixture.Ledger.ValidateIntegrity(CancellationToken.None));
    }

    [Fact]
    public void Same_host_concurrent_capacity_reservations_are_serialized()
    {
        using var fixture = LedgerFixture.Create("capacity", options =>
        {
            options.TempSpool.MaxTrackedSpools = 8;
            options.TempSpool.MaxTrackedEntries = 8;
        });
        var accepted = 0;

        Parallel.For(0, 32, _ =>
        {
            try
            {
                fixture.Ledger.ReserveSpool(SubmissionRouteKind.CareerApplication, CancellationToken.None);
                Interlocked.Increment(ref accepted);
            }
            catch (Exception exception) when (exception is InvalidOperationException or SqliteException)
            {
            }
        });

        Assert.Equal(8, accepted);
        Assert.Equal(8, fixture.Ledger.ValidateIntegrity(CancellationToken.None).TrackedSpools);
    }

    [Fact]
    public void Disk_floor_below_required_fails_readiness()
    {
        var volume = new ConfigurableSpoolVolumeFreeSpace(1_000);
        using var fixture = LedgerFixture.CreateWithVolume("disk-below", volume, options =>
        {
            options.TempSpool.MinFreeSpaceBytes = 1_000;
            options.TempSpool.WalHeadroomBytes = 1;
        }, start: false);

        Assert.False(fixture.Ledger.TryEnsureReady(CancellationToken.None, out var reason));
        Assert.Contains("free space", reason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Disk_floor_equal_to_required_passes_readiness()
    {
        var volume = new ConfigurableSpoolVolumeFreeSpace(1_001);
        using var fixture = LedgerFixture.CreateWithVolume("disk-equal", volume, options =>
        {
            options.TempSpool.MinFreeSpaceBytes = 1_000;
            options.TempSpool.WalHeadroomBytes = 1;
        });

        Assert.True(fixture.Ledger.TryEnsureReady(CancellationToken.None, out _));
    }

    [Fact]
    public void Disk_floor_above_required_passes_readiness()
    {
        var volume = new ConfigurableSpoolVolumeFreeSpace(5_000);
        using var fixture = LedgerFixture.CreateWithVolume("disk-above", volume, options =>
        {
            options.TempSpool.MinFreeSpaceBytes = 1_000;
            options.TempSpool.WalHeadroomBytes = 1;
        });

        Assert.True(fixture.Ledger.TryEnsureReady(CancellationToken.None, out _));
    }

    [Fact]
    public void Disk_floor_is_re_evaluated_between_readiness_checks()
    {
        var volume = new ConfigurableSpoolVolumeFreeSpace(10_000);
        using var fixture = LedgerFixture.CreateWithVolume("disk-cycle", volume, options =>
        {
            options.TempSpool.MinFreeSpaceBytes = 1_000;
            options.TempSpool.WalHeadroomBytes = 1;
        });

        Assert.True(fixture.Ledger.TryEnsureReady(CancellationToken.None, out _));

        volume.SetAvailableBytes(500);
        Assert.False(fixture.Ledger.TryEnsureReady(CancellationToken.None, out var reason));
        Assert.Contains("free space", reason, StringComparison.OrdinalIgnoreCase);

        volume.SetAvailableBytes(10_000);
        Assert.True(fixture.Ledger.TryEnsureReady(CancellationToken.None, out _));
    }

    [Fact]
    public void Disk_exhaustion_floor_fails_readiness_closed()
    {
        var volume = new ConfigurableSpoolVolumeFreeSpace(0);
        using var fixture = LedgerFixture.CreateWithVolume("disk-closed", volume, options =>
        {
            options.TempSpool.MinFreeSpaceBytes = 1;
            options.TempSpool.WalHeadroomBytes = 1;
        }, start: false);

        Assert.False(fixture.Ledger.TryEnsureReady(CancellationToken.None, out var reason));
        Assert.Contains("free space", reason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Corrupt_database_fails_restart_readiness_closed()
    {
        using var fixture = LedgerFixture.Create("corrupt");
        fixture.Stop();
        File.WriteAllBytes(fixture.Settings.DatabasePath, [0x13, 0x37, 0x42, 0x00]);

        fixture.Start();

        Assert.False(fixture.Ledger.TryEnsureReady(CancellationToken.None, out var reason));
        Assert.Contains("unavailable", reason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Configuration_mismatch_below_durable_capacity_fails_readiness()
    {
        using var fixture = LedgerFixture.Create("mismatch");
        fixture.Ledger.ReserveSpool(SubmissionRouteKind.CareerApplication, CancellationToken.None);
        fixture.Ledger.ReserveSpool(SubmissionRouteKind.CareerApplication, CancellationToken.None);
        fixture.Stop();
        fixture.Options.TempSpool.MaxTrackedSpools = 1;
        fixture.Options.TempSpool.MaxTrackedEntries = 1;
        fixture.Start();

        Assert.False(fixture.Ledger.TryEnsureReady(CancellationToken.None, out var reason));
        Assert.Contains("fingerprint", reason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Restart_rejects_tampered_capacity_counters_without_rewrite()
    {
        using var fixture = LedgerFixture.Create("counters");
        var spool = fixture.Ledger.ReserveSpool(SubmissionRouteKind.CareerApplication, CancellationToken.None);
        fixture.Ledger.ReserveFile(spool.SpoolId, CancellationToken.None);
        fixture.Stop();
        using (var connection = Open(fixture.Settings.DatabasePath))
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "UPDATE spool_meta SET tracked_spool_count=0, tracked_file_count=0, tracked_entry_count=0, reserved_bytes=0;";
            command.ExecuteNonQuery();
        }

        fixture.Start();

        Assert.False(fixture.Ledger.TryEnsureReady(CancellationToken.None, out var reason));
        Assert.Contains("capacity", reason ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        using (var connection = Open(fixture.Settings.DatabasePath))
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "SELECT tracked_spool_count, tracked_file_count FROM spool_meta WHERE id = 1;";
            using var reader = command.ExecuteReader();
            Assert.True(reader.Read());
            Assert.Equal(0, reader.GetInt32(0));
            Assert.Equal(0, reader.GetInt32(1));
        }
    }

    [Fact]
    public void File_states_are_forward_only()
    {
        using var fixture = LedgerFixture.Create("forward");
        var spool = fixture.Ledger.ReserveSpool(SubmissionRouteKind.CareerApplication, CancellationToken.None);
        var file = fixture.Ledger.ReserveFile(spool.SpoolId, CancellationToken.None);

        fixture.Ledger.MarkFileClosed(file.FileId, 99, CancellationToken.None);
        Assert.Equal(SpoolFileStates.Reserved,
            fixture.Ledger.ListFiles(spool.SpoolId, 1, CancellationToken.None).Single().State);
        fixture.Ledger.MarkFileWriting(file.FileId, CancellationToken.None);
        fixture.Ledger.MarkFileClosed(file.FileId, 99, CancellationToken.None);
        fixture.Ledger.MarkFileWriting(file.FileId, CancellationToken.None);
        Assert.Equal(SpoolFileStates.Closed,
            fixture.Ledger.ListFiles(spool.SpoolId, 1, CancellationToken.None).Single().State);
    }

    [Fact]
    public void Claim_renews_while_live_but_not_after_expiry()
    {
        using var fixture = LedgerFixture.Create("claims");
        var spool = fixture.Ledger.ReserveSpool(SubmissionRouteKind.CareerApplication, CancellationToken.None);
        fixture.Ledger.MarkCleanupPending(spool.SpoolId, CancellationToken.None);
        var claim = fixture.Ledger.TryClaimForCleanup(spool.SpoolId, TimeSpan.FromMinutes(1), CancellationToken.None);
        Assert.NotNull(claim);
        fixture.Clock.Advance(TimeSpan.FromSeconds(30));
        var renewed = fixture.Ledger.TryRenewClaim(claim, TimeSpan.FromMinutes(1), CancellationToken.None);
        Assert.NotNull(renewed);
        fixture.Clock.Advance(TimeSpan.FromMinutes(2));
        Assert.Null(fixture.Ledger.TryRenewClaim(renewed, TimeSpan.FromMinutes(1), CancellationToken.None));
        var replacement = fixture.Ledger.TryClaimForCleanup(spool.SpoolId, TimeSpan.FromMinutes(1), CancellationToken.None);
        Assert.NotNull(replacement);
        Assert.NotEqual(claim.Token, replacement.Token);
    }

    [Fact]
    public async Task Populated_spool_files_and_directories_are_registered_before_use()
    {
        using var fixture = LedgerFixture.Create("registered");
        var factory = new LocalSubmissionTempSpoolFactory(
            fixture.Ledger,
            Options.Create(fixture.Options),
            fixture.Clock,
            NullLogger<LocalSubmissionTempSpool>.Instance);
        await using var spool = factory.Create(SubmissionRouteKind.ServiceRequest);
        var write = await spool.CreateWritableFileAsync(CancellationToken.None);
        await write.Stream.WriteAsync(new byte[] { 0x25, 0x50, 0x44, 0x46 }, CancellationToken.None);
        await write.DisposeAsync();

        var directoryName = Path.GetFileName(spool.DirectoryPath);
        Assert.True(fixture.Ledger.IsTrackedSpool(directoryName, CancellationToken.None));
        var registered = fixture.Ledger.ListFiles(directoryName, 10, CancellationToken.None)
            .Select(file => file.OpaqueFileName)
            .ToHashSet(StringComparer.Ordinal);
        Assert.All(Directory.EnumerateFiles(spool.DirectoryPath), path =>
            Assert.Contains(Path.GetFileName(path), registered));
    }

    private static SqliteConnection Open(string path)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = SqliteOpenMode.ReadWrite,
            Pooling = false,
        }.ConnectionString);
        connection.Open();
        return connection;
    }
}

public sealed class SpoolOsLockAndWindowsSecurityTests
{
    [Fact]
    public void Independent_handles_enforce_exclusive_slot_lock_and_reuse()
    {
        using var fixture = LedgerFixture.Create("locks");
        using var first = fixture.Ledger.Locks.TryAcquire(0, TimeSpan.FromSeconds(1), TimeProvider.System, CancellationToken.None);
        Assert.NotNull(first);
        Assert.Null(fixture.Ledger.Locks.TryAcquire(0, TimeSpan.FromMilliseconds(150), TimeProvider.System, CancellationToken.None));
        first.Dispose();
        using var reused = fixture.Ledger.Locks.TryAcquire(0, TimeSpan.FromSeconds(1), TimeProvider.System, CancellationToken.None);
        Assert.NotNull(reused);
    }

    [Fact]
    public void Expired_claim_cannot_bypass_a_held_os_lock()
    {
        using var fixture = LedgerFixture.Create("claim-lock");
        var spool = fixture.Ledger.ReserveSpool(SubmissionRouteKind.CareerApplication, CancellationToken.None);
        fixture.Ledger.MarkCleanupPending(spool.SpoolId, CancellationToken.None);
        using var held = fixture.Ledger.Locks.TryAcquire(spool.LockSlot, TimeSpan.FromSeconds(1), fixture.Clock, CancellationToken.None);
        Assert.NotNull(held);
        Assert.NotNull(fixture.Ledger.TryClaimForCleanup(spool.SpoolId, TimeSpan.FromSeconds(1), CancellationToken.None));
        fixture.Clock.Advance(TimeSpan.FromMinutes(1));

        Assert.Null(fixture.Ledger.Locks.TryAcquire(spool.LockSlot, TimeSpan.FromMilliseconds(150), fixture.Clock, CancellationToken.None));
    }

    [WindowsFact]
    [SupportedOSPlatform("windows")]
    public void Windows_requires_local_drive_and_rejects_reparse_points()
    {
        RunWindowsReparseChecks();
    }

    [SupportedOSPlatform("windows")]
    private static void RunWindowsReparseChecks()
    {
        var security = new WindowsSpoolFilesystemSecurity();
        Assert.Throws<InvalidOperationException>(() => security.BindRoot(@"\\server\share\spool"));
        var root = Path.Combine(Path.GetTempPath(), $"asq-reparse-{Guid.NewGuid():N}");
        var target = Path.Combine(root, "target");
        var link = Path.Combine(root, "link");
        Directory.CreateDirectory(target);
        try
        {
            using var process = Process.Start(new ProcessStartInfo(
                "cmd.exe",
                $"/d /c mklink /J \"{link}\" \"{target}\"")
            {
                CreateNoWindow = true,
                RedirectStandardError = true,
                RedirectStandardOutput = true,
                UseShellExecute = false,
            });
            Assert.NotNull(process);
            Assert.True(process.WaitForExit(10_000), "Junction creation did not finish.");
            if (process.ExitCode != 0)
            {
                var detail = process.StandardError.ReadToEnd();
                throw new InvalidOperationException(
                    $"This host cannot create a junction reparse fixture (exit {process.ExitCode}). "
                    + "Windows reparse protection is not validated here. "
                    + detail);
            }

            Assert.Throws<InvalidOperationException>(() => security.RejectReparsePath(link));
        }
        finally
        {
            if (Directory.Exists(link))
            {
                Directory.Delete(link);
            }

            Directory.Delete(root, recursive: true);
        }
    }

    [WindowsFact]
    [SupportedOSPlatform("windows")]
    public void Windows_root_registry_database_and_sqlite_sidecars_have_private_owner_acl()
    {
        RunWindowsAclChecks();
    }

    [SupportedOSPlatform("windows")]
    private static void RunWindowsAclChecks()
    {
        using var fixture = LedgerFixture.Create("acl");
        using var identity = WindowsIdentity.GetCurrent();
        var expectedOwner = identity.User;
        Assert.NotNull(expectedOwner);
        AssertDirectory(fixture.Settings.Root, expectedOwner);
        AssertDirectory(fixture.Settings.DataDirectory, expectedOwner);
        AssertFile(fixture.Settings.LockRegistryPath, expectedOwner);
        AssertFile(fixture.Settings.DatabasePath, expectedOwner);
        AssertFile(fixture.Settings.DatabasePath + "-wal", expectedOwner);
        AssertFile(fixture.Settings.DatabasePath + "-shm", expectedOwner);
    }

    [SupportedOSPlatform("windows")]
    private static void AssertDirectory(string path, SecurityIdentifier owner)
    {
        var acl = new DirectoryInfo(path).GetAccessControl(AccessControlSections.Access | AccessControlSections.Owner);
        Assert.True(acl.AreAccessRulesProtected);
        Assert.Equal(owner, acl.GetOwner(typeof(SecurityIdentifier)));
    }

    [SupportedOSPlatform("windows")]
    private static void AssertFile(string path, SecurityIdentifier owner)
    {
        Assert.True(File.Exists(path), $"Expected protected spool file '{path}'.");
        var acl = new FileInfo(path).GetAccessControl(AccessControlSections.Access | AccessControlSections.Owner);
        Assert.True(acl.AreAccessRulesProtected);
        Assert.Equal(owner, acl.GetOwner(typeof(SecurityIdentifier)));
    }
}

internal sealed class LedgerFixture : IDisposable
{
    private readonly string _basePath;
    private readonly ConfigurableSpoolVolumeFreeSpace? _volumeFreeSpace;

    private LedgerFixture(
        string basePath,
        SubmissionsOptions options,
        bool start,
        ConfigurableSpoolVolumeFreeSpace? volumeFreeSpace)
    {
        _basePath = basePath;
        _volumeFreeSpace = volumeFreeSpace;
        Options = options;
        Clock = new TestTimeProvider(DateTimeOffset.UtcNow);
        Settings = SqliteSpoolLedgerSettings.Resolve(options);
        Ledger = NewLedger();
        if (start)
        {
            Ledger.EnsureReady(CancellationToken.None);
        }
    }

    internal SubmissionsOptions Options { get; }
    internal TestTimeProvider Clock { get; }
    internal SqliteSpoolLedgerSettings Settings { get; private set; }
    internal SqliteSpoolLedger Ledger { get; private set; }

    internal static LedgerFixture Create(string prefix, Action<SubmissionsOptions>? configure = null) =>
        CreateCore(prefix, configure, start: true, volumeFreeSpace: null);

    internal static LedgerFixture CreateUnready(string prefix, Action<SubmissionsOptions>? configure = null) =>
        CreateCore(prefix, configure, start: false, volumeFreeSpace: null);

    internal static LedgerFixture CreateWithVolume(
        string prefix,
        ConfigurableSpoolVolumeFreeSpace volumeFreeSpace,
        Action<SubmissionsOptions>? configure = null,
        bool start = true) =>
        CreateCore(prefix, configure, start, volumeFreeSpace);

    private static LedgerFixture CreateCore(
        string prefix,
        Action<SubmissionsOptions>? configure,
        bool start,
        ConfigurableSpoolVolumeFreeSpace? volumeFreeSpace)
    {
        var basePath = Path.Combine(Path.GetTempPath(), $"asq-{prefix}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(basePath);
        var options = new SubmissionsOptions
        {
            TempSpool =
            {
                RootPath = basePath,
                MaxTrackedSpools = 32,
                MaxTrackedFiles = 128,
                MaxTrackedEntries = 160,
                MinFreeSpaceBytes = 1,
                WalHeadroomBytes = 1,
            },
        };
        configure?.Invoke(options);
        return new LedgerFixture(basePath, options, start, volumeFreeSpace);
    }

    internal void Stop() => Ledger.Dispose();

    internal void Start()
    {
        Settings = SqliteSpoolLedgerSettings.Resolve(Options);
        Ledger = NewLedger();
    }

    internal void Restart()
    {
        Stop();
        Start();
        Ledger.EnsureReady(CancellationToken.None);
    }

    private SqliteSpoolLedger NewLedger() => new(
        Settings,
        Clock,
        NullLogger<SqliteSpoolLedger>.Instance,
        securityOverride: null,
        volumeFreeSpace: _volumeFreeSpace);

    public void Dispose()
    {
        Ledger.Dispose();
        try
        {
            if (Directory.Exists(_basePath))
            {
                Directory.Delete(_basePath, recursive: true);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }
}

internal sealed class TestTimeProvider(DateTimeOffset now) : TimeProvider
{
    private DateTimeOffset _now = now;
    public override DateTimeOffset GetUtcNow() => _now;
    internal void Advance(TimeSpan amount) => _now += amount;
}
