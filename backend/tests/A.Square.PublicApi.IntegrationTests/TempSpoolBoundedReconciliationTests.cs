using A.Square.PublicApi.Modules.Submissions.Application;
using A.Square.PublicApi.Modules.Submissions.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;

namespace A.Square.PublicApi.IntegrationTests;

public sealed class TempSpoolBoundedReconciliationTests
{
    [Fact]
    public void Abandoned_spool_and_its_tracked_files_are_removed()
    {
        using var harness = SpoolLedgerHarness.Create("removed");
        var directory = harness.CreateAbandoned(fileCount: 3, TimeSpan.FromHours(3));

        var result = harness.Reconcile();

        Assert.Equal(1, result.Examined);
        Assert.Equal(1, result.Deleted);
        Assert.Equal(0, result.Failed);
        Assert.False(Directory.Exists(directory));
        var integrity = harness.Ledger.ValidateIntegrity(CancellationToken.None);
        Assert.Equal(0, integrity.TrackedSpools);
        Assert.Equal(0, integrity.TrackedFiles);
        Assert.Equal(0, integrity.ReservedBytes);
    }

    [Fact]
    public void Per_spool_file_entry_cap_bounds_one_cycle_and_later_cycles_finish()
    {
        using var harness = SpoolLedgerHarness.Create("bounded", configure: options =>
        {
            options.TempSpool.MaxFileEntriesPerSpoolPerCycle = 2;
            options.TempSpool.CleanupBackoffBaseSeconds = 1;
            options.TempSpool.CleanupBackoffMaxSeconds = 1;
        });
        var directory = harness.CreateAbandoned(fileCount: 5, TimeSpan.FromHours(3));

        var first = harness.Reconcile();
        Assert.Equal(0, first.Deleted);
        Assert.Equal(2, first.EntriesDeleted);
        Assert.True(Directory.Exists(directory));
        Assert.Equal(5, harness.Ledger.ListFiles(Path.GetFileName(directory), 16, CancellationToken.None).Count);
        var partial = harness.Ledger.ValidateIntegrity(CancellationToken.None);
        Assert.Equal(1, partial.TrackedSpools);
        Assert.Equal(5, partial.TrackedFiles);

        var cycles = 0;
        while (Directory.Exists(directory) && cycles++ < 6)
        {
            harness.Advance(TimeSpan.FromSeconds(5));
            harness.Reconcile();
        }

        Assert.False(Directory.Exists(directory));
        Assert.True(cycles > 1);
    }

    [Fact]
    public void Recent_spool_is_preserved_while_the_aged_neighbour_is_reclaimed()
    {
        using var harness = SpoolLedgerHarness.Create("recent");
        var recent = harness.CreateAbandoned(fileCount: 1, TimeSpan.Zero);
        var aged = harness.CreateAbandoned(fileCount: 1, TimeSpan.FromHours(3));

        var result = harness.Reconcile();

        Assert.Equal(1, result.Deleted);
        Assert.True(Directory.Exists(recent));
        Assert.False(Directory.Exists(aged));
    }

    [Fact]
    public void Cleanup_row_cap_stops_early_and_later_cycles_progress()
    {
        using var harness = SpoolLedgerHarness.Create("row-cap", configure: options =>
            options.TempSpool.MaxCleanupRowsPerCycle = 2);
        var directories = new List<string>();
        for (var i = 0; i < 5; i++)
        {
            directories.Add(harness.CreateAbandoned(fileCount: 1, TimeSpan.FromHours(3)));
        }

        var first = harness.Reconcile();
        Assert.Equal(2, first.Examined);
        Assert.Equal(2, first.Deleted);
        Assert.Equal(3, directories.Count(Directory.Exists));

        var second = harness.Reconcile();
        Assert.Equal(2, second.Deleted);
        Assert.Equal(1, directories.Count(Directory.Exists));

        var third = harness.Reconcile();
        Assert.Equal(1, third.Deleted);
        Assert.DoesNotContain(directories, Directory.Exists);
    }

    [Fact]
    public void Held_slot_lock_defers_cleanup_to_a_later_cycle()
    {
        using var harness = SpoolLedgerHarness.Create("held");
        var reservation = harness.Ledger.ReserveSpool(
            SubmissionRouteKind.ServiceRequest,
            CancellationToken.None);
        var directoryHandle = harness.Ledger.Security.CreateDirectoryExclusive(
            harness.Ledger.Security.Data,
            reservation.SpoolId);
        var directory = directoryHandle.AbsolutePath;
        directoryHandle.Dispose();
        harness.Ledger.BackdateForTests(
            reservation.SpoolId,
            harness.Time.GetUtcNow() - TimeSpan.FromHours(3),
            CancellationToken.None);

        using (var held = harness.Ledger.Locks.TryAcquire(
                   reservation.LockSlot,
                   TimeSpan.FromSeconds(1),
                   harness.Time,
                   CancellationToken.None))
        {
            Assert.NotNull(held);
            var blocked = harness.Reconcile();
            Assert.Equal(0, blocked.Deleted);
            Assert.True(Directory.Exists(directory));
        }

        harness.Advance(TimeSpan.FromHours(2));
        var released = harness.Reconcile();
        Assert.Equal(1, released.Deleted);
        Assert.False(Directory.Exists(directory));
    }

    [Fact]
    public void Untracked_directory_is_preserved_and_counted()
    {
        using var harness = SpoolLedgerHarness.Create("untracked");
        var stale = Path.Combine(harness.Ledger.DataDirectory, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(stale);
        Directory.SetCreationTimeUtc(stale, DateTime.UtcNow.AddHours(-6));
        Directory.SetLastWriteTimeUtc(stale, DateTime.UtcNow.AddHours(-6));

        var result = harness.Reconcile();

        Assert.Equal(1, result.UnknownEntriesObserved);
        Assert.True(Directory.Exists(stale));
        Assert.False(harness.Ledger.TryEnsureReady(CancellationToken.None, out var reason));
        Assert.Contains("unknown", reason ?? string.Empty, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Cancelled_cycle_performs_no_work()
    {
        using var harness = SpoolLedgerHarness.Create("cancel");
        var directory = harness.CreateAbandoned(fileCount: 2, TimeSpan.FromHours(3));

        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var started = DateTime.UtcNow;
        TempSpoolReconciliationResult result;
        try
        {
            result = harness.Reconcile(cts.Token);
        }
        catch (OperationCanceledException)
        {
            result = default;
        }

        var elapsed = DateTime.UtcNow - started;

        Assert.True(elapsed < TimeSpan.FromSeconds(2), $"Spool cleanup ignored cancellation ({elapsed}).");
        Assert.Equal(0, result.Deleted);
        Assert.Equal(0, result.EntriesDeleted);
        Assert.True(Directory.Exists(directory));
    }

    [Fact]
    public void Slot_allocation_reuses_the_lowest_free_slot()
    {
        using var harness = SpoolLedgerHarness.Create("slots");
        var first = harness.Ledger.ReserveSpool(SubmissionRouteKind.CareerApplication, CancellationToken.None);
        var second = harness.Ledger.ReserveSpool(SubmissionRouteKind.CareerApplication, CancellationToken.None);
        Assert.Equal(0, first.LockSlot);
        Assert.Equal(1, second.LockSlot);

        Assert.True(harness.Ledger.TransitionToLive(first.SpoolId, first.RowVersion, CancellationToken.None));
        harness.Ledger.MarkCleanupPending(first.SpoolId, CancellationToken.None);
        var claim = harness.Ledger.TryClaimForCleanup(
            first.SpoolId,
            TimeSpan.FromMinutes(1),
            CancellationToken.None);
        Assert.NotNull(claim);
        Assert.True(harness.Ledger.FinalizeDelete(claim, CancellationToken.None));

        var third = harness.Ledger.ReserveSpool(SubmissionRouteKind.CareerApplication, CancellationToken.None);
        Assert.Equal(0, third.LockSlot);
    }

    [Fact]
    public void Tracked_spool_ceiling_is_enforced_by_the_ledger()
    {
        using var harness = SpoolLedgerHarness.Create("ceiling", configure: options =>
        {
            options.TempSpool.MaxTrackedSpools = 2;
            options.TempSpool.MaxTrackedEntries = 8;
        });
        harness.Ledger.ReserveSpool(SubmissionRouteKind.CareerApplication, CancellationToken.None);
        harness.Ledger.ReserveSpool(SubmissionRouteKind.CareerApplication, CancellationToken.None);

        Assert.Throws<InvalidOperationException>(() =>
            harness.Ledger.ReserveSpool(SubmissionRouteKind.CareerApplication, CancellationToken.None));
    }

    /// <summary>
    /// Owns a disposable ledger rooted in a private temp directory plus the controllable clock
    /// the reconciliation assertions depend on.
    /// </summary>
    internal sealed class SpoolLedgerHarness : IDisposable
    {
        private readonly string _base;

        private SpoolLedgerHarness(string basePath, SubmissionsOptions options, SqliteSpoolLedger ledger, MutableTimeProvider time)
        {
            _base = basePath;
            Options = options;
            Ledger = ledger;
            Time = time;
        }

        internal SubmissionsOptions Options { get; }

        internal SqliteSpoolLedger Ledger { get; }

        internal MutableTimeProvider Time { get; }

        internal static SpoolLedgerHarness Create(string prefix, Action<SubmissionsOptions>? configure = null)
        {
            var basePath = Path.Combine(Path.GetTempPath(), $"asq-{prefix}-{Guid.NewGuid():N}");
            Directory.CreateDirectory(basePath);
            var options = new SubmissionsOptions
            {
                TempSpool =
                {
                    RootPath = basePath,
                    MaxTrackedSpools = 16,
                    MaxTrackedFiles = 64,
                    MaxTrackedEntries = 128,
                    MinFreeSpaceBytes = 1,
                    WalHeadroomBytes = 1,
                },
            };
            configure?.Invoke(options);

            var time = new MutableTimeProvider(DateTimeOffset.UtcNow);
            var ledger = new SqliteSpoolLedger(
                SqliteSpoolLedgerSettings.Resolve(options),
                time,
                NullLogger<SqliteSpoolLedger>.Instance,
                securityOverride: null);
            ledger.EnsureReady(CancellationToken.None);
            return new SpoolLedgerHarness(basePath, options, ledger, time);
        }

        internal string CreateAbandoned(int fileCount, TimeSpan age)
        {
            var reservation = Ledger.ReserveSpool(SubmissionRouteKind.ServiceRequest, CancellationToken.None);
            using var directoryHandle = Ledger.Security.CreateDirectoryExclusive(
                Ledger.Security.Data,
                reservation.SpoolId);
            var directory = directoryHandle.AbsolutePath;
            Assert.True(Ledger.TransitionToLive(reservation.SpoolId, reservation.RowVersion, CancellationToken.None));
            for (var i = 0; i < fileCount; i++)
            {
                var file = Ledger.ReserveFile(reservation.SpoolId, CancellationToken.None);
                using var stream = Ledger.Security.CreateFileExclusive(
                    directoryHandle,
                    file.OpaqueFileName,
                    bufferSize: 1).Stream;
                stream.WriteByte(1);
            }

            Ledger.BackdateForTests(reservation.SpoolId, Time.GetUtcNow() - age, CancellationToken.None);
            return directory;
        }

        internal TempSpoolReconciliationResult Reconcile(CancellationToken cancellationToken = default) =>
            LocalSubmissionTempSpool.Reconcile(
                Ledger,
                Options,
                TimeSpan.FromHours(1),
                Time,
                cancellationToken,
                NullLogger<TempSpoolBoundedReconciliationTests>.Instance);

        internal void Advance(TimeSpan amount) => Time.Advance(amount);

        public void Dispose()
        {
            Ledger.Dispose();
            if (!Directory.Exists(_base))
            {
                return;
            }

            try
            {
                Directory.Delete(_base, recursive: true);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }

    internal sealed class MutableTimeProvider(DateTimeOffset start) : TimeProvider
    {
        private DateTimeOffset _now = start;

        public override DateTimeOffset GetUtcNow() => _now;

        internal void Advance(TimeSpan amount) => _now += amount;
    }
}
