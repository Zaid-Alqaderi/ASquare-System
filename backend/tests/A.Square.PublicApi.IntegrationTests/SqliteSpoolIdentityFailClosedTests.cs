using A.Square.PublicApi.Modules.Submissions.Application;
using A.Square.PublicApi.Modules.Submissions.Infrastructure;
using Microsoft.Data.Sqlite;
using System.Runtime.Versioning;

namespace A.Square.PublicApi.IntegrationTests;

public sealed class SqliteSpoolIdentityFailClosedTests
{
    [Fact]
    public void Compatible_capacity_increase_still_fails_closed_and_preserves_root()
    {
        using var fixture = LedgerFixture.Create("fp-up");
        fixture.Ledger.ReserveSpool(SubmissionRouteKind.CareerApplication, CancellationToken.None);
        fixture.Stop();
        var before = File.ReadAllBytes(fixture.Settings.DatabasePath);
        fixture.Options.TempSpool.MaxTrackedSpools = fixture.Options.TempSpool.MaxTrackedSpools + 32;
        fixture.Start();

        Assert.False(fixture.Ledger.TryEnsureReady(CancellationToken.None, out var reason));
        Assert.Contains("fingerprint", reason ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(before, File.ReadAllBytes(fixture.Settings.DatabasePath));
    }

    [Fact]
    public void Wrong_application_id_fails_closed_without_rewrite()
    {
        AssertRejectedPragma("appid", "application_id", "1", "application_id");
    }

    [Fact]
    public void Wrong_user_version_fails_closed_without_rewrite()
    {
        AssertRejectedPragma("userver", "user_version", "99", "user_version");
    }

    [Fact]
    public void Wrong_instance_id_fails_closed_and_preserves_root()
    {
        using var fixture = LedgerFixture.Create("instance", options => options.TempSpool.InstanceId = "original");
        fixture.Stop();
        var before = File.ReadAllBytes(fixture.Settings.DatabasePath);
        fixture.Options.TempSpool.InstanceId = "other-instance";
        fixture.Start();

        Assert.False(fixture.Ledger.TryEnsureReady(CancellationToken.None, out var reason));
        Assert.Contains("instance", reason ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(before, File.ReadAllBytes(fixture.Settings.DatabasePath));
    }

    [Fact]
    public void Schema_mismatch_fails_closed_and_preserves_root()
    {
        using var fixture = LedgerFixture.Create("schema");
        fixture.Stop();
        using (var connection = Open(fixture.Settings.DatabasePath))
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "DROP TABLE spool_files;";
            command.ExecuteNonQuery();
        }

        var before = File.ReadAllBytes(fixture.Settings.DatabasePath);
        fixture.Start();
        Assert.False(fixture.Ledger.TryEnsureReady(CancellationToken.None, out var reason));
        Assert.Contains("schema", reason ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(before, File.ReadAllBytes(fixture.Settings.DatabasePath));
    }

    [Fact]
    public void Max_page_count_mismatch_fails_closed_and_preserves_root()
    {
        using var fixture = LedgerFixture.Create("pages");
        fixture.Stop();
        var before = File.ReadAllBytes(fixture.Settings.DatabasePath);
        fixture.Options.TempSpool.SqliteMaxPageCount = 128;
        fixture.Start();
        Assert.False(fixture.Ledger.TryEnsureReady(CancellationToken.None, out var reason));
        Assert.Contains("fingerprint", reason ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(before, File.ReadAllBytes(fixture.Settings.DatabasePath));
    }

    [Fact]
    public void Physical_file_deletion_keeps_ledger_capacity_until_final_cas()
    {
        using var harness = TempSpoolBoundedReconciliationTests.SpoolLedgerHarness.Create(
            "cas-cap",
            options =>
            {
                options.TempSpool.MaxFileEntriesPerSpoolPerCycle = 8;
                options.TempSpool.MaxDeleteEntriesPerDirectory = 8;
            });
        var directory = harness.CreateAbandoned(fileCount: 3, TimeSpan.FromHours(3));
        foreach (var file in Directory.GetFiles(directory))
        {
            File.Delete(file);
        }

        var before = harness.Ledger.ValidateIntegrity(CancellationToken.None);
        Assert.Equal(1, before.TrackedSpools);
        Assert.Equal(3, before.TrackedFiles);

        using var held = harness.Ledger.Locks.TryAcquire(0, TimeSpan.FromSeconds(1), TimeProvider.System, CancellationToken.None);
        Assert.NotNull(held);
        var blocked = harness.Reconcile();
        Assert.Equal(0, blocked.Deleted);
        Assert.Equal(before, harness.Ledger.ValidateIntegrity(CancellationToken.None));
        Assert.Equal(3, harness.Ledger.ListFiles(Path.GetFileName(directory), 8, CancellationToken.None).Count);

        held.Dispose();
        var finalized = harness.Reconcile();
        Assert.Equal(1, finalized.Deleted);
        Assert.False(Directory.Exists(directory));
        Assert.Equal(new SpoolLedgerIntegrity(0, 0, 0, 0), harness.Ledger.ValidateIntegrity(CancellationToken.None));
    }

    [Fact]
    public void Failed_final_cas_keeps_child_rows_and_capacity()
    {
        using var harness = TempSpoolBoundedReconciliationTests.SpoolLedgerHarness.Create("cas-fail");
        var directory = harness.CreateAbandoned(fileCount: 2, TimeSpan.FromHours(3));
        var spoolId = Path.GetFileName(directory);
        var claim = harness.Ledger.TryClaimForCleanup(spoolId, TimeSpan.FromMinutes(1), CancellationToken.None);
        Assert.NotNull(claim);
        foreach (var file in Directory.GetFiles(directory))
        {
            File.Delete(file);
        }

        var before = harness.Ledger.ValidateIntegrity(CancellationToken.None);
        Assert.False(harness.Ledger.FinalizeDelete(
            claim with { Token = new string('0', 32) },
            CancellationToken.None));
        Assert.Equal(before, harness.Ledger.ValidateIntegrity(CancellationToken.None));
        Assert.Equal(2, harness.Ledger.ListFiles(spoolId, 8, CancellationToken.None).Count);
        Assert.True(harness.Ledger.FinalizeDelete(claim, CancellationToken.None));
        Assert.Equal(new SpoolLedgerIntegrity(0, 0, 0, 0), harness.Ledger.ValidateIntegrity(CancellationToken.None));
    }

    [Fact]
    public void Underflow_aborts_and_fails_readiness()
    {
        using var fixture = LedgerFixture.Create("underflow");
        fixture.Ledger.ReserveSpool(SubmissionRouteKind.CareerApplication, CancellationToken.None);
        fixture.Stop();
        using (var connection = Open(fixture.Settings.DatabasePath))
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "UPDATE spool_meta SET tracked_spool_count=0, tracked_entry_count=0, reserved_bytes=0;";
            command.ExecuteNonQuery();
            command.CommandText = "DELETE FROM spools;";
            var thrown = Assert.Throws<SqliteException>(() => command.ExecuteNonQuery());
            Assert.Contains("underflow", thrown.Message, StringComparison.OrdinalIgnoreCase);
        }

        fixture.Start();
        Assert.False(fixture.Ledger.TryEnsureReady(CancellationToken.None, out var reason));
        Assert.False(string.IsNullOrWhiteSpace(reason));
    }

    [WindowsFact]
    [SupportedOSPlatform("windows")]
    public void Windows_exclusive_directory_create_does_not_adopt_an_existing_name()
    {
        using var fixture = LedgerFixture.Create("excl-dir");
        const string name = "0123456789abcdef0123456789abcdef";
        using var first = fixture.Ledger.Security.CreateDirectoryExclusive(fixture.Ledger.Security.Data, name);
        Assert.Throws<InvalidOperationException>(() =>
            fixture.Ledger.Security.CreateDirectoryExclusive(fixture.Ledger.Security.Data, name));
        Assert.True(Directory.Exists(first.AbsolutePath));
    }

    private static void AssertRejectedPragma(string prefix, string pragma, string value, string reasonFragment)
    {
        using var fixture = LedgerFixture.Create(prefix);
        fixture.Stop();
        using (var connection = Open(fixture.Settings.DatabasePath))
        using (var command = connection.CreateCommand())
        {
            command.CommandText = $"PRAGMA {pragma}={value};";
            command.ExecuteNonQuery();
        }

        var before = File.ReadAllBytes(fixture.Settings.DatabasePath);
        fixture.Start();
        Assert.False(fixture.Ledger.TryEnsureReady(CancellationToken.None, out var reason));
        Assert.Contains(reasonFragment, reason ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(before, File.ReadAllBytes(fixture.Settings.DatabasePath));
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
