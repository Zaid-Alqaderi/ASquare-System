using System.Globalization;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using A.Square.PublicApi.Modules.Submissions.Application;
using A.Square.PublicApi.Modules.Submissions.Infrastructure;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;

namespace A.Square.PublicApi.IntegrationTests;

public sealed class SqliteSpoolSchemaTamperingTests
{
    [Theory]
    [InlineData("capacity", "DROP TRIGGER trg_spools_capacity; CREATE TRIGGER trg_spools_capacity BEFORE INSERT ON spools BEGIN SELECT 1; END;")]
    [InlineData("transition", "DROP TRIGGER trg_spools_insert; CREATE TRIGGER trg_spools_insert AFTER INSERT ON spools BEGIN SELECT 1; END;")]
    [InlineData("check", "CREATE TABLE extra(id INTEGER PRIMARY KEY);")]
    [InlineData("extra-trigger", "CREATE TRIGGER trg_extra AFTER INSERT ON spool_meta BEGIN SELECT 1; END;")]
    [InlineData("extra-index", "CREATE INDEX ix_extra ON spools(last_activity_utc);")]
    public void Schema_tampering_fails_readiness_and_preserves_root(string prefix, string tamperSql)
    {
        using var fixture = LedgerFixture.Create(prefix);
        fixture.Stop();
        using (var connection = Open(fixture.Settings.DatabasePath))
        using (var command = connection.CreateCommand())
        {
            command.CommandText = tamperSql;
            command.ExecuteNonQuery();
        }

        var before = File.ReadAllBytes(fixture.Settings.DatabasePath);
        fixture.Start();
        Assert.False(fixture.Ledger.TryEnsureReady(CancellationToken.None, out var reason));
        Assert.Contains("schema", reason ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(before, File.ReadAllBytes(fixture.Settings.DatabasePath));
    }

    [Fact]
    public void Altered_table_check_constraint_fails_readiness()
    {
        using var fixture = LedgerFixture.Create("route-check");
        fixture.Stop();
        using (var connection = Open(fixture.Settings.DatabasePath))
        {
            Execute(connection, """
                DROP TRIGGER IF EXISTS trg_spools_capacity;
                DROP TRIGGER IF EXISTS trg_spools_insert;
                DROP TRIGGER IF EXISTS trg_spools_delete;
                DROP TRIGGER IF EXISTS trg_spool_files_capacity;
                DROP TRIGGER IF EXISTS trg_spool_files_insert;
                DROP TRIGGER IF EXISTS trg_spool_files_delete;
                CREATE TABLE spools_bad (
                  spool_id TEXT PRIMARY KEY,
                  route_kind TEXT NOT NULL,
                  state TEXT NOT NULL,
                  route_reserved_bytes INTEGER NOT NULL,
                  max_file_count INTEGER NOT NULL,
                  actual_bytes INTEGER NOT NULL DEFAULT 0,
                  lock_slot INTEGER NOT NULL UNIQUE,
                  writer_token TEXT NULL,
                  writer_expires_utc TEXT NULL,
                  claim_token TEXT NULL,
                  claim_expires_utc TEXT NULL,
                  row_version INTEGER NOT NULL DEFAULT 1,
                  failure_count INTEGER NOT NULL DEFAULT 0,
                  next_eligible_utc TEXT NULL,
                  created_utc TEXT NOT NULL,
                  updated_utc TEXT NOT NULL,
                  last_activity_utc TEXT NOT NULL
                );
                DROP TABLE spools;
                ALTER TABLE spools_bad RENAME TO spools;
                """);
        }

        var before = File.ReadAllBytes(fixture.Settings.DatabasePath);
        fixture.Start();
        Assert.False(fixture.Ledger.TryEnsureReady(CancellationToken.None, out _));
        Assert.Equal(before, File.ReadAllBytes(fixture.Settings.DatabasePath));
    }

    [Fact]
    public void Altered_foreign_key_behavior_fails_readiness()
    {
        using var fixture = LedgerFixture.Create("fk");
        fixture.Stop();
        using (var connection = Open(fixture.Settings.DatabasePath))
        {
            Execute(connection, """
                DROP TRIGGER IF EXISTS trg_spool_files_capacity;
                DROP TRIGGER IF EXISTS trg_spool_files_insert;
                DROP TRIGGER IF EXISTS trg_spool_files_delete;
                CREATE TABLE spool_files_bad (
                  file_id TEXT PRIMARY KEY,
                  spool_id TEXT NOT NULL REFERENCES spools(spool_id) ON DELETE CASCADE,
                  ordinal INTEGER NOT NULL,
                  opaque_filename TEXT NOT NULL,
                  state TEXT NOT NULL,
                  reserved_bytes INTEGER NOT NULL DEFAULT 0,
                  actual_bytes INTEGER NOT NULL DEFAULT 0,
                  created_utc TEXT NOT NULL,
                  updated_utc TEXT NOT NULL
                );
                DROP TABLE spool_files;
                ALTER TABLE spool_files_bad RENAME TO spool_files;
                """);
        }

        var before = File.ReadAllBytes(fixture.Settings.DatabasePath);
        fixture.Start();
        Assert.False(fixture.Ledger.TryEnsureReady(CancellationToken.None, out _));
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

    private static void Execute(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }
}

public sealed class SqliteSpoolPreExistingEmptyDatabaseTests
{
    [Fact]
    public void Absent_database_is_created_and_initialized()
    {
        using var fixture = LedgerFixture.CreateUnready("absent");
        Assert.True(fixture.Ledger.TryEnsureReady(CancellationToken.None, out _));
        Assert.True(File.Exists(fixture.Settings.DatabasePath));
        Assert.True(new FileInfo(fixture.Settings.DatabasePath).Length > 0);
    }

    [Fact]
    public void Pre_existing_zero_byte_file_is_rejected_and_preserved()
    {
        using var fixture = LedgerFixture.Create("zero-byte");
        fixture.Stop();
        File.WriteAllBytes(fixture.Settings.DatabasePath, []);
        var before = File.ReadAllBytes(fixture.Settings.DatabasePath);
        var beforeWrite = File.GetLastWriteTimeUtc(fixture.Settings.DatabasePath);
        fixture.Start();
        Assert.False(fixture.Ledger.TryEnsureReady(CancellationToken.None, out var reason));
        Assert.False(string.IsNullOrWhiteSpace(reason));
        Assert.Equal(before, File.ReadAllBytes(fixture.Settings.DatabasePath));
        Assert.Equal(beforeWrite, File.GetLastWriteTimeUtc(fixture.Settings.DatabasePath));
    }

    [Fact]
    public void Pre_existing_empty_valid_sqlite_file_is_rejected_and_preserved()
    {
        using var fixture = LedgerFixture.Create("empty-sqlite");
        fixture.Stop();
        File.Delete(fixture.Settings.DatabasePath);
        using (var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = fixture.Settings.DatabasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Pooling = false,
        }.ConnectionString))
        {
            connection.Open();
        }

        var before = File.ReadAllBytes(fixture.Settings.DatabasePath);
        fixture.Start();
        Assert.False(fixture.Ledger.TryEnsureReady(CancellationToken.None, out var reason));
        Assert.False(string.IsNullOrWhiteSpace(reason));
        Assert.Equal(before, File.ReadAllBytes(fixture.Settings.DatabasePath));
    }

    [Fact]
    public void Crash_after_exclusive_create_before_identity_is_rejected_on_next_start()
    {
        using var fixture = LedgerFixture.Create("crash-empty");
        fixture.Stop();
        File.Delete(fixture.Settings.DatabasePath);
        using var security = SpoolFilesystemSecurityFactory.Create();
        security.BindRoot(fixture.Settings.Root);
        var created = security.CreateFileExclusive(
            security.Root,
            SqliteSpoolConstants.DatabaseFileName,
            bufferSize: 1);
        using (created.Stream)
        {
            created.Stream.Flush(flushToDisk: true);
        }

        Assert.True(created.CreatedByThisAttempt);
        var before = File.ReadAllBytes(fixture.Settings.DatabasePath);
        fixture.Start();
        Assert.False(fixture.Ledger.TryEnsureReady(CancellationToken.None, out var reason));
        Assert.False(string.IsNullOrWhiteSpace(reason));
        Assert.Equal(before, File.ReadAllBytes(fixture.Settings.DatabasePath));
    }
}

public sealed class SqliteSpoolMaxPageCountValidationTests
{
    [Fact]
    public void Max_page_count_is_connection_local_and_applied_only_after_identity()
    {
        using var fixture = LedgerFixture.Create("page-local");
        fixture.Stop();
        long reopened;
        using (var connection = Open(fixture.Settings.DatabasePath))
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "PRAGMA max_page_count;";
            reopened = Convert.ToInt64(command.ExecuteScalar(), CultureInfo.InvariantCulture);
        }

        Assert.NotEqual(fixture.Settings.SqliteMaxPageCount, reopened);
        var before = File.ReadAllBytes(fixture.Settings.DatabasePath);
        fixture.Start();
        Assert.True(fixture.Ledger.TryEnsureReady(CancellationToken.None, out _));
        fixture.Stop();
        Assert.Equal(before, File.ReadAllBytes(fixture.Settings.DatabasePath));
    }

    [Fact]
    public void Configured_max_page_count_change_fails_fingerprint_without_rewrite()
    {
        using var fixture = LedgerFixture.Create("page-cfg");
        fixture.Stop();
        var before = File.ReadAllBytes(fixture.Settings.DatabasePath);
        fixture.Options.TempSpool.SqliteMaxPageCount = 128;
        fixture.Start();
        Assert.False(fixture.Ledger.TryEnsureReady(CancellationToken.None, out var reason));
        Assert.Contains("fingerprint", reason ?? string.Empty, StringComparison.OrdinalIgnoreCase);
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

public sealed class SqliteSpoolCleanupFailureCasTests
{
    [Fact]
    public void RecordCleanupFailure_requires_current_owner_predicate()
    {
        using var fixture = LedgerFixture.Create("cleanup-cas");
        var reservation = fixture.Ledger.ReserveSpool(SubmissionRouteKind.CareerApplication, CancellationToken.None);
        Assert.True(fixture.Ledger.TransitionToLive(reservation.SpoolId, reservation.RowVersion, CancellationToken.None));
        fixture.Ledger.MarkCleanupPending(reservation.SpoolId, CancellationToken.None);
        var claim = fixture.Ledger.TryClaimForCleanup(reservation.SpoolId, TimeSpan.FromMinutes(1), CancellationToken.None);
        Assert.NotNull(claim);

        Assert.True(fixture.Ledger.RecordCleanupFailure(claim, TimeSpan.FromMinutes(1), CancellationToken.None));
        Assert.False(fixture.Ledger.RecordCleanupFailure(claim, TimeSpan.FromMinutes(1), CancellationToken.None));

        var replacement = fixture.Ledger.TryClaimForCleanup(reservation.SpoolId, TimeSpan.FromMinutes(1), CancellationToken.None);
        Assert.NotNull(replacement);
        Assert.False(fixture.Ledger.RecordCleanupFailure(
            replacement with { Token = new string('0', 32) },
            TimeSpan.FromMinutes(1),
            CancellationToken.None));
        Assert.False(fixture.Ledger.RecordCleanupFailure(
            replacement with { LockSlot = replacement.LockSlot + 1 },
            TimeSpan.FromMinutes(1),
            CancellationToken.None));
        Assert.False(fixture.Ledger.RecordCleanupFailure(
            replacement with { RowVersion = replacement.RowVersion - 1 },
            TimeSpan.FromMinutes(1),
            CancellationToken.None));
        Assert.True(fixture.Ledger.RecordCleanupFailure(replacement, TimeSpan.FromMinutes(1), CancellationToken.None));
    }

    [Fact]
    public void Expired_claim_does_not_record_cleanup_failure()
    {
        using var fixture = LedgerFixture.Create("cleanup-expired");
        var reservation = fixture.Ledger.ReserveSpool(SubmissionRouteKind.CareerApplication, CancellationToken.None);
        Assert.True(fixture.Ledger.TransitionToLive(reservation.SpoolId, reservation.RowVersion, CancellationToken.None));
        fixture.Ledger.MarkCleanupPending(reservation.SpoolId, CancellationToken.None);
        var claim = fixture.Ledger.TryClaimForCleanup(
            reservation.SpoolId,
            TimeSpan.FromMilliseconds(1),
            CancellationToken.None);
        Assert.NotNull(claim);
        fixture.Clock.Advance(TimeSpan.FromSeconds(2));
        Assert.False(fixture.Ledger.RecordCleanupFailure(claim, TimeSpan.FromMinutes(1), CancellationToken.None));
    }
}

[SupportedOSPlatform("linux")]
[Collection("Spool native lock hooks")]
public sealed class LinuxSpoolOfdLockTests : IDisposable
{
    public LinuxSpoolOfdLockTests()
    {
        SpoolByteRangeLock.ResetLinuxTestHooks();
    }

    public void Dispose()
    {
        SpoolByteRangeLock.ResetLinuxTestHooks();
    }

    [LinuxFact]
    public void Production_fcntl_path_classifies_contention_and_supports_probe()
    {
        using var fixture = LedgerFixture.Create("ofd-probe");
        fixture.Ledger.Locks.VerifyOfdLockSupport();
    }

    [LinuxFact]
    public void Unexpected_errno_fails_readiness()
    {
        using var fixture = LedgerFixture.CreateUnready("ofd-err");
        SpoolByteRangeLock.LinuxFcntlOverride = (int descriptor, int command, ref SpoolByteRangeLock.Flock record) =>
        {
            Marshal.SetLastPInvokeError(999);
            return -1;
        };

        Assert.False(fixture.Ledger.TryEnsureReady(CancellationToken.None, out var reason));
        Assert.Contains("open file description", reason ?? string.Empty, StringComparison.OrdinalIgnoreCase);
    }

    [LinuxFact]
    public void Einval_errno_fails_readiness()
    {
        using var fixture = LedgerFixture.CreateUnready("ofd-einval");
        SpoolByteRangeLock.LinuxFcntlOverride = (int descriptor, int command, ref SpoolByteRangeLock.Flock record) =>
        {
            Marshal.SetLastPInvokeError(22);
            return -1;
        };

        Assert.False(fixture.Ledger.TryEnsureReady(CancellationToken.None, out _));
    }
}
