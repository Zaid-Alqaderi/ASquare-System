using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using A.Square.PublicApi.Modules.Submissions.Application;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace A.Square.PublicApi.Modules.Submissions.Infrastructure;

internal readonly record struct SpoolReservation(
    string SpoolId,
    int LockSlot,
    long ReservedBytes,
    int MaxFiles,
    long RowVersion);

internal readonly record struct SpoolFileReservation(string FileId, string OpaqueFileName, int Ordinal);

internal readonly record struct SpoolFileEntry(string FileId, string OpaqueFileName, string State);

internal readonly record struct SpoolCleanupCandidate(
    string SpoolId,
    int LockSlot,
    string State,
    long RowVersion,
    int FailureCount,
    DateTimeOffset LastActivityUtc);

internal sealed record SpoolCleanupClaim(
    string SpoolId,
    int LockSlot,
    long RowVersion,
    string Token);

internal sealed class SpoolIdentityException : InvalidOperationException
{
    public SpoolIdentityException(string message) : base(message)
    {
    }
}

internal readonly record struct SpoolLedgerIntegrity(
    int TrackedSpools,
    int TrackedFiles,
    int TrackedEntries,
    long ReservedBytes);

internal sealed record SqliteSpoolLedgerSettings(
    string Root,
    string DataDirectory,
    string DatabasePath,
    string LockRegistryPath,
    string InstanceId,
    int MaxTrackedSpools,
    int MaxTrackedFiles,
    int MaxTrackedEntries,
    long MaxReservedBytes,
    int SqliteMaxPageCount,
    long WalHeadroomBytes,
    long MinFreeSpaceBytes,
    int BusyTimeoutMs,
    int CommandTimeoutSeconds,
    long JournalSizeLimitBytes,
    int WalAutocheckpointPages)
{
    internal static SqliteSpoolLedgerSettings Resolve(SubmissionsOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var spool = options.TempSpool;
        var basePath = string.IsNullOrWhiteSpace(spool.RootPath)
            ? Path.Combine(Path.GetTempPath(), "asquare-submission-spool")
            : spool.RootPath;
        var root = SpoolPaths.Normalize(Path.Combine(basePath, SqliteSpoolConstants.RootDirectoryName));

        return new SqliteSpoolLedgerSettings(
            root,
            Path.Combine(root, SqliteSpoolConstants.DataDirectoryName),
            Path.Combine(root, SqliteSpoolConstants.DatabaseFileName),
            Path.Combine(root, SqliteSpoolConstants.LockRegistryFileName),
            string.IsNullOrWhiteSpace(spool.InstanceId) ? "default" : spool.InstanceId.Trim(),
            Positive(spool.MaxTrackedSpools, 512),
            Positive(spool.MaxTrackedFiles, 2_048),
            Positive(spool.MaxTrackedEntries, 4_096),
            Positive(spool.MaxReservedBytes, 8_000_000_000),
            Positive(spool.SqliteMaxPageCount, 65_536),
            Positive(spool.WalHeadroomBytes, 64_000_000),
            Positive(spool.MinFreeSpaceBytes, 1_000_000_000),
            Positive(spool.BusyTimeoutMs, 5_000),
            Positive(spool.CommandTimeoutSeconds, 15),
            Positive(spool.JournalSizeLimitBytes, 32_000_000),
            Positive(spool.WalAutocheckpointPages, 256));
    }

    private static int Positive(int value, int fallback) => value > 0 ? value : fallback;

    private static long Positive(long value, long fallback) => value > 0 ? value : fallback;

    /// <summary>Identifies the capacity contract recorded in <c>spool_meta</c>.</summary>
    internal string Fingerprint()
    {
        var material = string.Join(
            '|',
            SqliteSpoolConstants.UserVersion,
            MaxTrackedSpools,
            MaxTrackedFiles,
            MaxTrackedEntries,
            MaxReservedBytes,
            SqliteMaxPageCount);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(material)))[..32].ToLowerInvariant();
    }
}

/// <summary>
/// The only component permitted to execute spool mutation SQL. It owns the SQLite file for
/// the host lifetime, serialises writers in-process, and uses <c>BEGIN IMMEDIATE</c> so a
/// second host process cannot interleave slot allocation or capacity accounting.
/// </summary>
internal sealed class SqliteSpoolLedger : IDisposable
{
    private const string TimestampFormat = "yyyy-MM-ddTHH:mm:ss.fffffff'Z'";

    private readonly SqliteSpoolLedgerSettings _settings;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<SqliteSpoolLedger> _logger;
    private readonly ISpoolFilesystemSecurity? _securityOverride;
    private readonly ISpoolVolumeFreeSpace _volumeFreeSpace;
    private readonly Lock _writer = new();

    private SqliteConnection? _anchor;
    private ISpoolFilesystemSecurity? _security;
    private SpoolOsLockRegistry? _locks;
    private bool _ready;
    private string? _failureReason;
    private bool _disposed;
    private bool _identityRejected;

    public SqliteSpoolLedger(
        IOptions<SubmissionsOptions> options,
        TimeProvider timeProvider,
        ILogger<SqliteSpoolLedger> logger)
        : this(SqliteSpoolLedgerSettings.Resolve(options.Value), timeProvider, logger, securityOverride: null, volumeFreeSpace: null)
    {
    }

    internal SqliteSpoolLedger(
        SqliteSpoolLedgerSettings settings,
        TimeProvider timeProvider,
        ILogger<SqliteSpoolLedger> logger,
        ISpoolFilesystemSecurity? securityOverride)
        : this(settings, timeProvider, logger, securityOverride, volumeFreeSpace: null)
    {
    }

    internal SqliteSpoolLedger(
        SqliteSpoolLedgerSettings settings,
        TimeProvider timeProvider,
        ILogger<SqliteSpoolLedger> logger,
        ISpoolFilesystemSecurity? securityOverride,
        ISpoolVolumeFreeSpace? volumeFreeSpace)
    {
        _settings = settings;
        _timeProvider = timeProvider;
        _logger = logger;
        _securityOverride = securityOverride;
        _volumeFreeSpace = volumeFreeSpace ?? DriveInfoSpoolVolumeFreeSpace.Instance;
    }

    internal string Root => _settings.Root;

    internal string DataDirectory => _settings.DataDirectory;

    internal int MaxTrackedSpools => _settings.MaxTrackedSpools;

    internal string? FailureReason => _failureReason;

    internal ISpoolFilesystemSecurity Security =>
        _security ?? throw new InvalidOperationException("The submission temp spool is not ready.");

    internal SpoolOsLockRegistry Locks =>
        _locks ?? throw new InvalidOperationException("The submission temp spool is not ready.");

    /// <summary>Bootstraps the root, registry, and database once. Throws when the spool cannot be trusted.</summary>
    internal void EnsureReady(CancellationToken cancellationToken)
    {
        if (!TryEnsureReady(cancellationToken, out var reason))
        {
            throw new InvalidOperationException(reason);
        }
    }

    /// <summary>
    /// Bootstrap + integrity for reconciliation cycles. Unknown data-root entries are
    /// observed and preserved; they fail public readiness via <see cref="TryEnsureReady"/>
    /// but must not block reclaiming tracked abandoned spools.
    /// </summary>
    internal bool TryEnsureReadyForReconciliation(CancellationToken cancellationToken, out string? failureReason)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            failureReason = null;
            return false;
        }

        cancellationToken.ThrowIfCancellationRequested();
        lock (_writer)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_identityRejected)
            {
                failureReason = _failureReason ?? "The submission temp spool ledger identity is invalid.";
                return false;
            }

            try
            {
                if (!_ready)
                {
                    Bootstrap(cancellationToken);
                    _ready = true;
                }
                else
                {
                    EnsureFreeSpace();
                }

                if (!ValidateTrackedIntegrity(cancellationToken, out failureReason))
                {
                    _ready = false;
                    _failureReason = failureReason;
                    return false;
                }

                failureReason = null;
                return true;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (SpoolIdentityException exception)
            {
                _ready = false;
                _identityRejected = true;
                _failureReason = exception.Message;
                failureReason = _failureReason;
                _logger.LogError(exception, "Submission temp spool ledger identity was rejected.");
                DisposeAnchor();
                return false;
            }
            catch (Exception exception) when (exception is IOException or InvalidOperationException or UnauthorizedAccessException or ArgumentException)
            {
                _ready = false;
                _failureReason = exception.Message;
                failureReason = _failureReason;
                _logger.LogError(exception, "Submission temp spool ledger reconciliation readiness failed.");
                DisposeAnchor();
                return false;
            }
            catch (Exception exception)
            {
                _ready = false;
                _failureReason = "The submission temp spool ledger is unavailable.";
                failureReason = _failureReason;
                _logger.LogError(exception, "Submission temp spool ledger reconciliation readiness failed.");
                DisposeAnchor();
                return false;
            }
        }
    }

    internal bool TryEnsureReady(CancellationToken cancellationToken, out string? failureReason)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_writer)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_identityRejected)
            {
                failureReason = _failureReason ?? "The submission temp spool ledger identity is invalid.";
                return false;
            }

            try
            {
                if (!_ready)
                {
                    Bootstrap(cancellationToken);
                    _ready = true;
                }
                else
                {
                    EnsureFreeSpace();
                }

                if (!ValidateTrackedIntegrity(cancellationToken, out failureReason))
                {
                    _ready = false;
                    _failureReason = failureReason;
                    return false;
                }

                if (CountUnknownDataEntries(cancellationToken) > 0)
                {
                    failureReason = "The submission temp spool data root contains unknown entries.";
                    _failureReason = failureReason;
                    return false;
                }

                _failureReason = null;
                failureReason = null;
                return true;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (SpoolIdentityException exception)
            {
                _ready = false;
                _identityRejected = true;
                _failureReason = exception.Message;
                failureReason = _failureReason;
                _logger.LogError(exception, "Submission temp spool ledger identity was rejected.");
                DisposeAnchor();
                return false;
            }
            catch (Exception exception) when (exception is IOException or InvalidOperationException or UnauthorizedAccessException or ArgumentException)
            {
                _ready = false;
                _failureReason = exception.Message;
                failureReason = _failureReason;
                _logger.LogError(exception, "Submission temp spool ledger readiness failed.");
                DisposeAnchor();
                return false;
            }
            catch (Exception exception)
            {
                _ready = false;
                _failureReason = "The submission temp spool ledger is unavailable.";
                failureReason = _failureReason;
                _logger.LogError(exception, "Submission temp spool ledger readiness failed.");
                DisposeAnchor();
                return false;
            }
        }
    }

    private int CountUnknownDataEntries(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var names = Security.ListNames(Security.Data, _settings.MaxTrackedSpools + 1);
        var unknown = 0;
        foreach (var name in names)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!IsTrackedSpoolUnlocked(name, cancellationToken))
            {
                unknown++;
            }
        }

        return unknown;
    }

    private bool IsTrackedSpoolUnlocked(string directoryName, CancellationToken cancellationToken)
    {
        if (!SpoolPaths.IsOpaqueName(directoryName))
        {
            return false;
        }

        var connection = RequireConnection(cancellationToken);
        var exists = ExecuteScalar(connection, SqliteSpoolSql.SpoolExists, ("$id", directoryName));
        return exists is not null && Convert.ToInt64(exists, CultureInfo.InvariantCulture) != 0;
    }

    private bool ValidateTrackedIntegrity(CancellationToken cancellationToken, out string? failureReason)
    {
        var connection = RequireConnection(cancellationToken);
        var spoolCount = Convert.ToInt32(
            ExecuteScalar(connection, "SELECT COUNT(*) FROM spools;") ?? 0,
            CultureInfo.InvariantCulture);
        var fileCount = Convert.ToInt32(
            ExecuteScalar(connection, "SELECT COUNT(*) FROM spool_files;") ?? 0,
            CultureInfo.InvariantCulture);
        var reserved = Convert.ToInt64(
            ExecuteScalar(connection, "SELECT COALESCE(SUM(route_reserved_bytes), 0) FROM spools;") ?? 0L,
            CultureInfo.InvariantCulture);
        using var command = CreateCommand(
            connection,
            "SELECT tracked_spool_count, tracked_file_count, tracked_entry_count, reserved_bytes FROM spool_meta WHERE id = 1;");
        using var reader = command.ExecuteReader();
        if (!reader.Read())
        {
            failureReason = "The submission temp spool metadata row is missing.";
            return false;
        }

        if (reader.GetInt32(0) != spoolCount
            || reader.GetInt32(1) != fileCount
            || reader.GetInt32(2) != spoolCount + fileCount
            || reader.GetInt64(3) != reserved)
        {
            failureReason = "The submission temp spool capacity counters do not match ledger rows.";
            return false;
        }

        failureReason = null;
        return true;
    }

    internal SpoolReservation ReserveSpool(SubmissionRouteKind routeKind, CancellationToken cancellationToken)
    {
        var route = SpoolRouteKinds.From(routeKind);
        var reservedBytes = SpoolRouteKinds.ReservedBytes(routeKind);
        var maxFiles = SpoolRouteKinds.MaxFiles(routeKind);
        var spoolId = Guid.NewGuid().ToString("N");
        var now = Now();

        lock (_writer)
        {
            var connection = RequireConnection(cancellationToken);
            return InTransaction(connection, cancellationToken, () =>
            {
                var slot = ExecuteScalar(connection, SqliteSpoolSql.LowestFreeSlot, ("$max", _settings.MaxTrackedSpools));
                if (slot is null)
                {
                    throw new InvalidOperationException("The submission temp spool has no free capacity.");
                }

                var lockSlot = Convert.ToInt32(slot, CultureInfo.InvariantCulture);
                ExecuteNonQuery(
                    connection,
                    SqliteSpoolSql.InsertSpool,
                    ("$id", spoolId),
                    ("$route", route),
                    ("$state", SpoolStates.Reserved),
                    ("$reserved", reservedBytes),
                    ("$maxFiles", maxFiles),
                    ("$slot", lockSlot),
                    ("$now", now));
                return new SpoolReservation(spoolId, lockSlot, reservedBytes, maxFiles, RowVersion: 1);
            });
        }
    }

    internal bool TransitionToLive(string spoolId, long expectedVersion, CancellationToken cancellationToken)
    {
        lock (_writer)
        {
            var connection = RequireConnection(cancellationToken);
            return ExecuteNonQuery(
                connection,
                SqliteSpoolSql.TransitionToLive,
                ("$id", spoolId),
                ("$version", expectedVersion),
                ("$state", SpoolStates.Live),
                ("$from", SpoolStates.Reserved),
                ("$now", Now())) == 1;
        }
    }

    internal SpoolFileReservation ReserveFile(string spoolId, CancellationToken cancellationToken)
    {
        var fileId = Guid.NewGuid().ToString("N");
        var opaqueFileName = Guid.NewGuid().ToString("N");
        var now = Now();

        lock (_writer)
        {
            var connection = RequireConnection(cancellationToken);
            return InTransaction(connection, cancellationToken, () =>
            {
                var ordinalValue = ExecuteScalar(connection, SqliteSpoolSql.NextOrdinal, ("$spool", spoolId));
                var ordinal = ordinalValue is null ? 0 : Convert.ToInt32(ordinalValue, CultureInfo.InvariantCulture);
                ExecuteNonQuery(
                    connection,
                    SqliteSpoolSql.InsertFile,
                    ("$id", fileId),
                    ("$spool", spoolId),
                    ("$ordinal", ordinal),
                    ("$name", opaqueFileName),
                    ("$state", SpoolFileStates.Reserved),
                    ("$now", now));
                ExecuteNonQuery(connection, SqliteSpoolSql.TouchSpool, ("$id", spoolId), ("$now", now));
                return new SpoolFileReservation(fileId, opaqueFileName, ordinal);
            });
        }
    }

    internal void MarkFileWriting(string fileId, CancellationToken cancellationToken)
    {
        lock (_writer)
        {
            var connection = RequireConnection(cancellationToken);
            ExecuteNonQuery(
                connection,
                SqliteSpoolSql.MarkFileState,
                ("$id", fileId),
                ("$state", SpoolFileStates.Writing),
                ("$from", SpoolFileStates.Reserved),
                ("$now", Now()));
        }
    }

    internal void MarkFileClosed(string fileId, long actualBytes, CancellationToken cancellationToken)
    {
        var now = Now();
        lock (_writer)
        {
            var connection = RequireConnection(cancellationToken);
            InTransaction(connection, cancellationToken, () =>
            {
                ExecuteNonQuery(
                    connection,
                    SqliteSpoolSql.MarkFileClosed,
                    ("$id", fileId),
                    ("$state", SpoolFileStates.Closed),
                    ("$from", SpoolFileStates.Writing),
                    ("$bytes", actualBytes),
                    ("$now", now));
                ExecuteNonQuery(connection, SqliteSpoolSql.RecomputeSpoolBytes, ("$file", fileId), ("$now", now));
                return true;
            });
        }
    }

    internal void MarkCleanupPending(string spoolId, CancellationToken cancellationToken)
    {
        lock (_writer)
        {
            var connection = RequireConnection(cancellationToken);
            ExecuteNonQuery(
                connection,
                SqliteSpoolSql.MarkCleanupPending,
                ("$id", spoolId),
                ("$state", SpoolStates.CleanupPending),
                ("$now", Now()));
        }
    }

    internal SpoolCleanupClaim? TryClaimForCleanup(
        string spoolId,
        int lockSlot,
        long expectedVersion,
        TimeSpan claimTimeout,
        CancellationToken cancellationToken)
    {
        var token = Guid.NewGuid().ToString("N");
        var now = _timeProvider.GetUtcNow();
        lock (_writer)
        {
            var connection = RequireConnection(cancellationToken);
            return InTransaction(connection, cancellationToken, () =>
            {
                var claimed = ExecuteNonQuery(
                    connection,
                    SqliteSpoolSql.ClaimForCleanup,
                    ("$id", spoolId),
                    ("$slot", lockSlot),
                    ("$version", expectedVersion),
                    ("$token", token),
                    ("$expires", Format(now + claimTimeout)),
                    ("$now", Format(now)));
                if (claimed != 1)
                {
                    return (SpoolCleanupClaim?)null;
                }

                return new SpoolCleanupClaim(spoolId, lockSlot, expectedVersion + 1, token);
            });
        }
    }

    internal SpoolCleanupClaim? TryClaimForCleanup(string spoolId, TimeSpan claimTimeout, CancellationToken cancellationToken)
    {
        lock (_writer)
        {
            var connection = RequireConnection(cancellationToken);
            using var command = CreateCommand(
                connection,
                "SELECT lock_slot, row_version FROM spools WHERE spool_id = $id;",
                ("$id", spoolId));
            using var reader = command.ExecuteReader();
            if (!reader.Read())
            {
                return null;
            }

            var slot = reader.GetInt32(0);
            var version = reader.GetInt64(1);
            reader.Dispose();
            var token = Guid.NewGuid().ToString("N");
            var now = _timeProvider.GetUtcNow();
            return InTransaction(connection, cancellationToken, () =>
            {
                var claimed = ExecuteNonQuery(
                    connection,
                    SqliteSpoolSql.ClaimForCleanup,
                    ("$id", spoolId),
                    ("$slot", slot),
                    ("$version", version),
                    ("$token", token),
                    ("$expires", Format(now + claimTimeout)),
                    ("$now", Format(now)));
                return claimed == 1
                    ? new SpoolCleanupClaim(spoolId, slot, version + 1, token)
                    : null;
            });
        }
    }

    internal SpoolCleanupClaim? TryRenewClaim(
        SpoolCleanupClaim claim,
        TimeSpan claimTimeout,
        CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow();
        lock (_writer)
        {
            var connection = RequireConnection(cancellationToken);
            var renewed = ExecuteNonQuery(
                connection,
                SqliteSpoolSql.RenewClaim,
                ("$id", claim.SpoolId),
                ("$slot", claim.LockSlot),
                ("$version", claim.RowVersion),
                ("$state", SpoolStates.CleanupPending),
                ("$token", claim.Token),
                ("$expires", Format(now + claimTimeout)),
                ("$now", Format(now)));
            return renewed == 1
                ? claim with { RowVersion = claim.RowVersion + 1 }
                : null;
        }
    }

    internal bool RecordCleanupFailure(
        SpoolCleanupClaim claim,
        TimeSpan backoff,
        CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow();
        lock (_writer)
        {
            var connection = RequireConnection(cancellationToken);
            var affected = ExecuteNonQuery(
                connection,
                SqliteSpoolSql.RecordCleanupFailure,
                ("$id", claim.SpoolId),
                ("$slot", claim.LockSlot),
                ("$version", claim.RowVersion),
                ("$state", SpoolStates.CleanupPending),
                ("$token", claim.Token),
                ("$now", Format(now)),
                ("$eligible", Format(now + backoff)));
            return affected == 1;
        }
    }

    /// <summary>Removes the tracked children and then the parent row under one immediate transaction.</summary>
    internal bool FinalizeDelete(SpoolCleanupClaim claim, CancellationToken cancellationToken)
    {
        var now = Now();
        lock (_writer)
        {
            var connection = RequireConnection(cancellationToken);
            return InTransaction(connection, cancellationToken, () =>
            {
                var owned = ExecuteScalar(
                    connection,
                    SqliteSpoolSql.ClaimMatches,
                    ("$id", claim.SpoolId),
                    ("$slot", claim.LockSlot),
                    ("$version", claim.RowVersion),
                    ("$state", SpoolStates.CleanupPending),
                    ("$token", claim.Token),
                    ("$now", now));
                if (owned is null || Convert.ToInt64(owned, CultureInfo.InvariantCulture) == 0)
                {
                    return false;
                }

                ExecuteNonQuery(connection, SqliteSpoolSql.DeleteFilesForSpool, ("$spool", claim.SpoolId));
                return ExecuteNonQuery(connection, SqliteSpoolSql.DeleteSpool, ("$id", claim.SpoolId)) == 1;
            });
        }
    }

    internal IReadOnlyList<SpoolCleanupCandidate> ListEligibleCleanup(
        DateTimeOffset cutoff,
        int limit,
        CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow();
        var candidates = new List<SpoolCleanupCandidate>();
        lock (_writer)
        {
            var connection = RequireConnection(cancellationToken);
            using var command = CreateCommand(
                connection,
                SqliteSpoolSql.ListEligibleCleanup,
                ("$cleanup", SpoolStates.CleanupPending),
                ("$cutoff", Format(cutoff)),
                ("$now", Format(now)),
                ("$limit", limit > 0 ? limit : 1));
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                cancellationToken.ThrowIfCancellationRequested();
                candidates.Add(new SpoolCleanupCandidate(
                    reader.GetString(0),
                    reader.GetInt32(1),
                    reader.GetString(2),
                    reader.GetInt64(3),
                    reader.GetInt32(4),
                    Parse(reader.GetString(5))));
            }
        }

        return candidates;
    }

    internal IReadOnlyList<SpoolFileEntry> ListFiles(string spoolId, int limit, CancellationToken cancellationToken)
    {
        var entries = new List<SpoolFileEntry>();
        lock (_writer)
        {
            var connection = RequireConnection(cancellationToken);
            using var command = CreateCommand(
                connection,
                SqliteSpoolSql.ListFiles,
                ("$spool", spoolId),
                ("$limit", limit > 0 ? limit : 1));
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                cancellationToken.ThrowIfCancellationRequested();
                entries.Add(new SpoolFileEntry(reader.GetString(0), reader.GetString(1), reader.GetString(2)));
            }
        }

        return entries;
    }

    /// <summary>Supports unknown-entry validation: reports whether a data directory name is tracked.</summary>
    internal bool IsTrackedSpool(string directoryName, CancellationToken cancellationToken)
    {
        if (!SpoolPaths.IsOpaqueName(directoryName))
        {
            return false;
        }

        lock (_writer)
        {
            var connection = RequireConnection(cancellationToken);
            var tracked = ExecuteScalar(connection, SqliteSpoolSql.SpoolExists, ("$id", directoryName));
            return tracked is not null && Convert.ToInt64(tracked, CultureInfo.InvariantCulture) == 1;
        }
    }

    internal SpoolLedgerIntegrity ValidateIntegrity(CancellationToken cancellationToken)
    {
        lock (_writer)
        {
            var connection = RequireConnection(cancellationToken);
            using var command = CreateCommand(connection, SqliteSpoolSql.SelectCounters);
            using var reader = command.ExecuteReader();
            if (!reader.Read())
            {
                throw new InvalidOperationException("The submission temp spool metadata row is missing.");
            }

            return new SpoolLedgerIntegrity(
                reader.GetInt32(0),
                reader.GetInt32(1),
                reader.GetInt32(2),
                reader.GetInt64(3));
        }
    }

    internal void Compact(CancellationToken cancellationToken)
    {
        lock (_writer)
        {
            var connection = RequireConnection(cancellationToken);
            ExecuteNonQuery(connection, "PRAGMA incremental_vacuum;");
        }
    }

    /// <summary>Test-only seam that ages a tracked spool so reconciliation treats it as abandoned.</summary>
    internal void BackdateForTests(string spoolId, DateTimeOffset instant, CancellationToken cancellationToken)
    {
        lock (_writer)
        {
            var connection = RequireConnection(cancellationToken);
            ExecuteNonQuery(
                connection,
                SqliteSpoolSql.Backdate,
                ("$id", spoolId),
                ("$now", Format(instant)));
        }
    }

    public void Dispose()
    {
        lock (_writer)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _ready = false;
            DisposeAnchor();
        }
    }

    private void Bootstrap(CancellationToken cancellationToken)
    {
        var security = _securityOverride ?? SpoolFilesystemSecurityFactory.Create();
        security.BindRoot(_settings.Root);
        EnsureFreeSpace();

        var locks = new SpoolOsLockRegistry(security, _settings.LockRegistryPath, _settings.MaxTrackedSpools);

        cancellationToken.ThrowIfCancellationRequested();
        var databaseExisted = security.TryStat(
            security.Root,
            SqliteSpoolConstants.DatabaseFileName,
            out var databaseKind);
        if (databaseExisted && databaseKind != SpoolFsEntryKind.File)
        {
            throw new SpoolIdentityException("The submission temp spool database is not a regular file.");
        }

        var createdByThisBootstrapAttempt = false;
        if (!databaseExisted)
        {
            var created = security.CreateFileExclusive(
                security.Root,
                SqliteSpoolConstants.DatabaseFileName,
                bufferSize: 1);
            createdByThisBootstrapAttempt = created.CreatedByThisAttempt;
            using (created.Stream)
            {
                created.Stream.Flush(flushToDisk: true);
            }
        }

        var connection = OpenConnection();
        try
        {
            var empty = IsEmptyDatabase(connection);
            if (empty)
            {
                if (!createdByThisBootstrapAttempt)
                {
                    throw new SpoolIdentityException(
                        "The submission temp spool database exists without ledger identity.");
                }

                locks.EnsureRegistryFile();
                locks.VerifyOfdLockSupport();
                ApplyNewDatabasePragmas(connection);
                ExecuteNonQuery(connection, SqliteSpoolSql.Schema);
                InsertInitialMeta(connection, cancellationToken);
                VerifyNewDatabasePragmas(connection);
            }
            else
            {
                EnsureIntegrityCheck(connection);
                ValidateExistingIdentity(connection);
                ApplyExistingDatabasePragmas(connection);
                locks.EnsureRegistryFile();
                locks.VerifyOfdLockSupport();
            }

            RestrictSqliteFiles(security);
            cancellationToken.ThrowIfCancellationRequested();
            EnsureIntegrityCheck(connection);
        }
        catch
        {
            connection.Dispose();
            throw;
        }

        _anchor = connection;
        _security = security;
        _locks = locks;
    }

    private void RestrictSqliteFiles(ISpoolFilesystemSecurity security)
    {
        foreach (var name in new[]
                 {
                     SqliteSpoolConstants.DatabaseFileName,
                     SqliteSpoolConstants.DatabaseFileName + "-wal",
                     SqliteSpoolConstants.DatabaseFileName + "-shm",
                 })
        {
            if (security.TryStat(security.Root, name, out var kind) && kind == SpoolFsEntryKind.File)
            {
                security.EnforcePrivateFile(security.Root, name);
            }
        }
    }

    private void EnsureFreeSpace()
    {
        var required = checked(_settings.MinFreeSpaceBytes + _settings.WalHeadroomBytes);
        var available = _volumeFreeSpace.GetAvailableFreeSpaceBytes(_settings.Root);
        if (available < required)
        {
            throw new InvalidOperationException(
                "The submission temp spool volume does not have the required free space.");
        }
    }

    private SqliteConnection OpenConnection()
    {
        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = _settings.DatabasePath,
            Mode = SqliteOpenMode.ReadWrite,
            Cache = SqliteCacheMode.Private,
            Pooling = false,
            ForeignKeys = true,
            DefaultTimeout = _settings.CommandTimeoutSeconds,
        };
        var connection = new SqliteConnection(builder.ConnectionString);
        connection.Open();
        return connection;
    }

    /// <summary>
    /// Page size and auto-vacuum must be established before WAL and before any schema page
    /// is written, so the ordering here is load bearing.
    /// </summary>
    private void ApplyNewDatabasePragmas(SqliteConnection connection)
    {
        ExecuteNonQuery(connection, $"PRAGMA page_size={SqliteSpoolConstants.PageSize};");
        ExecuteNonQuery(connection, "PRAGMA auto_vacuum=INCREMENTAL;");
        ExecuteNonQuery(connection, "PRAGMA journal_mode=WAL;");
        ApplyRuntimePragmas(connection);
        ExecuteNonQuery(connection, $"PRAGMA application_id={SqliteSpoolConstants.ApplicationId};");
        ExecuteNonQuery(connection, $"PRAGMA user_version={SqliteSpoolConstants.UserVersion};");
        ExecuteNonQuery(connection, $"PRAGMA max_page_count={_settings.SqliteMaxPageCount};");
    }

    /// <summary>
    /// Connection-local runtime pragmas for an existing ledger. SQLite does not persist
    /// <c>max_page_count</c> in the database file, so the ceiling is applied only after
    /// durable identity/schema checks succeed and is then verified on this connection.
    /// </summary>
    private void ApplyExistingDatabasePragmas(SqliteConnection connection)
    {
        ApplyRuntimePragmas(connection);
        ExecuteNonQuery(connection, $"PRAGMA max_page_count={_settings.SqliteMaxPageCount};");
        AssertPragma(connection, "max_page_count", _settings.SqliteMaxPageCount);
    }

    private void ApplyRuntimePragmas(SqliteConnection connection)
    {
        ExecuteNonQuery(connection, "PRAGMA journal_mode=WAL;");
        ExecuteNonQuery(connection, "PRAGMA synchronous=FULL;");
        ExecuteNonQuery(connection, "PRAGMA foreign_keys=ON;");
        ExecuteNonQuery(connection, "PRAGMA trusted_schema=OFF;");
        ExecuteNonQuery(connection, $"PRAGMA journal_size_limit={_settings.JournalSizeLimitBytes};");
        ExecuteNonQuery(connection, $"PRAGMA wal_autocheckpoint={_settings.WalAutocheckpointPages};");
        ExecuteNonQuery(connection, $"PRAGMA busy_timeout={_settings.BusyTimeoutMs};");
    }

    private void VerifyNewDatabasePragmas(SqliteConnection connection)
    {
        AssertPragma(connection, "application_id", SqliteSpoolConstants.ApplicationId);
        AssertPragma(connection, "user_version", SqliteSpoolConstants.UserVersion);
        AssertPragma(connection, "max_page_count", _settings.SqliteMaxPageCount);
        AssertPragma(connection, "page_size", SqliteSpoolConstants.PageSize);
    }

    private bool IsEmptyDatabase(SqliteConnection connection)
    {
        var count = Convert.ToInt64(
            ExecuteScalar(connection, "SELECT COUNT(*) FROM sqlite_master;") ?? 0L,
            CultureInfo.InvariantCulture);
        return count == 0;
    }

    private void InsertInitialMeta(SqliteConnection connection, CancellationToken cancellationToken)
    {
        var fingerprint = _settings.Fingerprint();
        InTransaction(connection, cancellationToken, () =>
        {
            ExecuteNonQuery(
                connection,
                SqliteSpoolSql.InsertMeta,
                ("$version", SqliteSpoolConstants.UserVersion),
                ("$application", SqliteSpoolConstants.ApplicationId),
                ("$instance", _settings.InstanceId),
                ("$fingerprint", fingerprint),
                ("$maxSpools", _settings.MaxTrackedSpools),
                ("$maxFiles", _settings.MaxTrackedFiles),
                ("$maxEntries", _settings.MaxTrackedEntries),
                ("$maxBytes", _settings.MaxReservedBytes),
                ("$now", Now()));
            return true;
        });
    }

    private void ValidateExistingIdentity(SqliteConnection connection)
    {
        EnsureIntegrityCheck(connection);
        AssertPragma(connection, "application_id", SqliteSpoolConstants.ApplicationId);
        AssertPragma(connection, "user_version", SqliteSpoolConstants.UserVersion);
        AssertPragma(connection, "page_size", SqliteSpoolConstants.PageSize);
        SqliteSpoolSchemaManifest.ValidateExisting(connection);

        using var meta = CreateCommand(
            connection,
            """
            SELECT schema_version, application_id, instance_id, config_fingerprint,
                   max_tracked_spools, max_tracked_files, max_tracked_entries, max_reserved_bytes,
                   tracked_spool_count, tracked_file_count, tracked_entry_count, reserved_bytes
            FROM spool_meta WHERE id = 1;
            """);
        using var row = meta.ExecuteReader();
        if (!row.Read())
        {
            throw new SpoolIdentityException("The submission temp spool metadata row is missing.");
        }

        if (row.GetInt32(0) != SqliteSpoolConstants.UserVersion
            || row.GetInt32(1) != SqliteSpoolConstants.ApplicationId)
        {
            throw new SpoolIdentityException("The submission temp spool identity constants do not match.");
        }

        if (!string.Equals(row.GetString(2), _settings.InstanceId, StringComparison.Ordinal))
        {
            throw new SpoolIdentityException("The submission temp spool instance identity does not match.");
        }

        if (!string.Equals(row.GetString(3), _settings.Fingerprint(), StringComparison.Ordinal)
            || row.GetInt32(4) != _settings.MaxTrackedSpools
            || row.GetInt32(5) != _settings.MaxTrackedFiles
            || row.GetInt32(6) != _settings.MaxTrackedEntries
            || row.GetInt64(7) != _settings.MaxReservedBytes)
        {
            throw new SpoolIdentityException(
                "The submission temp spool configuration fingerprint does not match.");
        }

        var spoolCount = Convert.ToInt32(
            ExecuteScalar(connection, "SELECT COUNT(*) FROM spools;") ?? 0,
            CultureInfo.InvariantCulture);
        var fileCount = Convert.ToInt32(
            ExecuteScalar(connection, "SELECT COUNT(*) FROM spool_files;") ?? 0,
            CultureInfo.InvariantCulture);
        var reserved = Convert.ToInt64(
            ExecuteScalar(connection, "SELECT COALESCE(SUM(route_reserved_bytes), 0) FROM spools;") ?? 0L,
            CultureInfo.InvariantCulture);
        if (row.GetInt32(8) != spoolCount
            || row.GetInt32(9) != fileCount
            || row.GetInt32(10) != spoolCount + fileCount
            || row.GetInt64(11) != reserved)
        {
            throw new SpoolIdentityException(
                "The submission temp spool capacity counters do not match ledger rows.");
        }
    }

    private void AssertPragma(SqliteConnection connection, string name, long expected)
    {
        var value = Convert.ToInt64(
            ExecuteScalar(connection, $"PRAGMA {name};") ?? 0L,
            CultureInfo.InvariantCulture);
        if (value != expected)
        {
            throw new SpoolIdentityException(
                $"The submission temp spool {name} does not match the configured identity.");
        }
    }

    private void EnsureIntegrityCheck(SqliteConnection connection)
    {
        using var command = CreateCommand(connection, "PRAGMA quick_check;");
        var result = command.ExecuteScalar() as string;
        if (!string.Equals(result, "ok", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("The submission temp spool database failed its integrity check.");
        }
    }

    private SqliteConnection RequireConnection(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!_ready || _anchor is null)
        {
            throw new InvalidOperationException(_failureReason ?? "The submission temp spool is not ready.");
        }

        return _anchor;
    }

    private T InTransaction<T>(SqliteConnection connection, CancellationToken cancellationToken, Func<T> body)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ExecuteNonQuery(connection, "BEGIN IMMEDIATE;");
        try
        {
            var result = body();
            ExecuteNonQuery(connection, "COMMIT;");
            return result;
        }
        catch
        {
            TryRollback(connection);
            throw;
        }
    }

    private void TryRollback(SqliteConnection connection)
    {
        try
        {
            ExecuteNonQuery(connection, "ROLLBACK;");
        }
        catch (SqliteException exception)
        {
            _logger.LogWarning(exception, "Submission temp spool ledger rollback failed.");
        }
    }

    private SqliteCommand CreateCommand(
        SqliteConnection connection,
        string sql,
        params (string Name, object? Value)[] parameters)
    {
        var command = connection.CreateCommand();
        command.CommandText = sql;
        command.CommandTimeout = _settings.CommandTimeoutSeconds;
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        }

        return command;
    }

    private int ExecuteNonQuery(
        SqliteConnection connection,
        string sql,
        params (string Name, object? Value)[] parameters)
    {
        using var command = CreateCommand(connection, sql, parameters);
        return command.ExecuteNonQuery();
    }

    private object? ExecuteScalar(
        SqliteConnection connection,
        string sql,
        params (string Name, object? Value)[] parameters)
    {
        using var command = CreateCommand(connection, sql, parameters);
        var value = command.ExecuteScalar();
        return value is DBNull ? null : value;
    }

    private void DisposeAnchor()
    {
        if (_anchor is not null)
        {
            try
            {
                ExecuteNonQuery(_anchor, "PRAGMA wal_checkpoint(TRUNCATE);");
            }
            catch
            {
                // Anchor is closing; checkpoint failure must not block handle release.
            }

            _anchor.Dispose();
        }

        _anchor = null;
        _locks = null;
        var security = _security;
        _security = null;
        security?.Dispose();
    }

    private string Now() => Format(_timeProvider.GetUtcNow());

    private static string Format(DateTimeOffset instant) =>
        instant.UtcDateTime.ToString(TimestampFormat, CultureInfo.InvariantCulture);

    private static DateTimeOffset Parse(string value) =>
        DateTimeOffset.ParseExact(
            value,
            TimestampFormat,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);

    /// <summary>
    /// Every spool statement lives here and nowhere else, so the ledger stays the single
    /// mutation path for the SQLite file.
    /// </summary>
    private static class SqliteSpoolSql
    {
        internal const string Schema = SqliteSpoolSchemaManifest.CanonicalDdl;

        internal const string InsertMeta = """
            INSERT INTO spool_meta (
              id, schema_version, application_id, instance_id, config_fingerprint,
              max_tracked_spools, max_tracked_files, max_tracked_entries, max_reserved_bytes, created_utc)
            VALUES (1, $version, $application, $instance, $fingerprint,
              $maxSpools, $maxFiles, $maxEntries, $maxBytes, $now)
            ON CONFLICT(id) DO NOTHING;
            """;

        internal const string SelectFingerprint = "SELECT config_fingerprint FROM spool_meta WHERE id = 1;";

        internal const string UpdateMetaLimits = """
            UPDATE spool_meta
            SET instance_id = $instance,
                config_fingerprint = $fingerprint,
                max_tracked_spools = $maxSpools,
                max_tracked_files = $maxFiles,
                max_tracked_entries = $maxEntries,
                max_reserved_bytes = $maxBytes
            WHERE id = 1;
            """;

        internal const string RecomputeCounters = """
            UPDATE spool_meta
            SET tracked_spool_count = (SELECT COUNT(*) FROM spools),
                tracked_file_count = (SELECT COUNT(*) FROM spool_files),
                tracked_entry_count = (SELECT COUNT(*) FROM spools) + (SELECT COUNT(*) FROM spool_files),
                reserved_bytes = (SELECT COALESCE(SUM(route_reserved_bytes), 0) FROM spools)
            WHERE id = 1;
            """;

        internal const string SelectCounters = """
            SELECT tracked_spool_count, tracked_file_count, tracked_entry_count, reserved_bytes
            FROM spool_meta WHERE id = 1;
            """;

        internal const string LowestFreeSlot = """
            SELECT MIN(candidate) FROM (
              SELECT 0 AS candidate WHERE NOT EXISTS (SELECT 1 FROM spools WHERE lock_slot = 0)
              UNION ALL
              SELECT lock_slot + 1 FROM spools
               WHERE lock_slot + 1 < $max
                 AND lock_slot + 1 NOT IN (SELECT lock_slot FROM spools)
            );
            """;

        internal const string InsertSpool = """
            INSERT INTO spools (
              spool_id, route_kind, state, route_reserved_bytes, max_file_count, lock_slot,
              created_utc, updated_utc, last_activity_utc)
            VALUES ($id, $route, $state, $reserved, $maxFiles, $slot, $now, $now, $now);
            """;

        internal const string TransitionToLive = """
            UPDATE spools
            SET state = $state, row_version = row_version + 1, updated_utc = $now, last_activity_utc = $now
            WHERE spool_id = $id AND row_version = $version AND state = $from;
            """;

        internal const string NextOrdinal =
            "SELECT COALESCE(MAX(ordinal) + 1, 0) FROM spool_files WHERE spool_id = $spool;";

        internal const string InsertFile = """
            INSERT INTO spool_files (
              file_id, spool_id, ordinal, opaque_filename, state, created_utc, updated_utc)
            VALUES ($id, $spool, $ordinal, $name, $state, $now, $now);
            """;

        internal const string TouchSpool = """
            UPDATE spools
            SET last_activity_utc = $now, updated_utc = $now, row_version = row_version + 1
            WHERE spool_id = $id;
            """;

        internal const string MarkFileState = """
            UPDATE spool_files SET state = $state, updated_utc = $now
            WHERE file_id = $id AND state = $from;
            """;

        internal const string MarkFileClosed = """
            UPDATE spool_files SET state = $state, actual_bytes = $bytes, updated_utc = $now
            WHERE file_id = $id AND state = $from;
            """;

        internal const string RecomputeSpoolBytes = """
            UPDATE spools
            SET actual_bytes = (
                  SELECT COALESCE(SUM(actual_bytes), 0) FROM spool_files
                   WHERE spool_files.spool_id = spools.spool_id),
                updated_utc = $now,
                last_activity_utc = $now,
                row_version = row_version + 1
            WHERE spool_id = (SELECT spool_id FROM spool_files WHERE file_id = $file);
            """;

        internal const string MarkCleanupPending = """
            UPDATE spools
            SET state = $state, updated_utc = $now, last_activity_utc = $now, row_version = row_version + 1
            WHERE spool_id = $id;
            """;

        internal const string ClaimForCleanup = """
            UPDATE spools
            SET state = 'CleanupPending',
                claim_token = $token, claim_expires_utc = $expires, updated_utc = $now,
                row_version = row_version + 1
            WHERE spool_id = $id
              AND lock_slot = $slot
              AND row_version = $version
              AND (claim_token IS NULL OR claim_expires_utc <= $now)
              AND state IN ('Reserved', 'Live', 'CleanupPending');
            """;

        internal const string RenewClaim = """
            UPDATE spools
            SET claim_expires_utc = $expires, updated_utc = $now, row_version = row_version + 1
            WHERE spool_id = $id
              AND lock_slot = $slot
              AND row_version = $version
              AND state = $state
              AND claim_token = $token
              AND claim_expires_utc > $now;
            """;

        internal const string RecordCleanupFailure = """
            UPDATE spools
            SET failure_count = failure_count + 1,
                next_eligible_utc = $eligible,
                claim_token = NULL,
                claim_expires_utc = NULL,
                updated_utc = $now,
                row_version = row_version + 1
            WHERE spool_id = $id
              AND lock_slot = $slot
              AND row_version = $version
              AND state = $state
              AND claim_token = $token
              AND claim_expires_utc > $now;
            """;

        internal const string ClaimMatches = """
            SELECT COUNT(*) FROM spools
            WHERE spool_id = $id
              AND lock_slot = $slot
              AND row_version = $version
              AND state = $state
              AND claim_token = $token
              AND claim_expires_utc > $now;
            """;

        internal const string DeleteFilesForSpool = "DELETE FROM spool_files WHERE spool_id = $spool;";

        internal const string DeleteSpool = "DELETE FROM spools WHERE spool_id = $id;";

        internal const string ListEligibleCleanup = """
            SELECT spool_id, lock_slot, state, row_version, failure_count, last_activity_utc
            FROM spools
            WHERE (state = $cleanup OR last_activity_utc <= $cutoff)
              AND (next_eligible_utc IS NULL OR next_eligible_utc <= $now)
              AND (claim_token IS NULL OR claim_expires_utc <= $now)
            ORDER BY last_activity_utc, spool_id
            LIMIT $limit;
            """;

        internal const string ListFiles = """
            SELECT file_id, opaque_filename, state FROM spool_files
            WHERE spool_id = $spool ORDER BY ordinal LIMIT $limit;
            """;

        internal const string SpoolExists = "SELECT EXISTS(SELECT 1 FROM spools WHERE spool_id = $id);";

        internal const string Backdate = """
            UPDATE spools
            SET created_utc = $now, updated_utc = $now, last_activity_utc = $now,
                next_eligible_utc = NULL, claim_token = NULL, claim_expires_utc = NULL
            WHERE spool_id = $id;
            """;
    }
}
