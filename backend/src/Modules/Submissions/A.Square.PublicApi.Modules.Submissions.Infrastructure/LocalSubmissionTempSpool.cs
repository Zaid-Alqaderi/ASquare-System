using A.Square.PublicApi.Modules.Submissions.Application;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace A.Square.PublicApi.Modules.Submissions.Infrastructure;

internal readonly record struct TempSpoolReconciliationResult(
    int Examined,
    int Deleted,
    int Failed,
    int EntriesDeleted = 0,
    int EntriesFailed = 0,
    int LedgerRowsRead = 0,
    int UnknownEntriesObserved = 0);

internal sealed class LocalSubmissionTempSpoolFactory : ISubmissionTempSpoolFactory
{
    private readonly SqliteSpoolLedger _ledger;
    private readonly SubmissionsOptions _options;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<LocalSubmissionTempSpool> _logger;

    public LocalSubmissionTempSpoolFactory(
        SqliteSpoolLedger ledger,
        IOptions<SubmissionsOptions> options,
        TimeProvider timeProvider,
        ILogger<LocalSubmissionTempSpool> logger)
    {
        _ledger = ledger;
        _options = options.Value;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public ISubmissionTempSpool Create(SubmissionRouteKind routeKind) =>
        LocalSubmissionTempSpool.Open(_ledger, _options, _timeProvider, _logger, routeKind);
}

/// <summary>
/// One acceptance session's private spool directory. The SQLite ledger owns every tracked
/// row and the operating-system lock registry owns the exclusion, so this type only
/// sequences them and performs the bounded filesystem work.
/// </summary>
internal sealed class LocalSubmissionTempSpool : ISubmissionTempSpool
{
    private readonly SqliteSpoolLedger _ledger;
    private readonly SubmissionsOptions _options;
    private readonly ILogger _logger;
    private readonly SpoolSlotLock _slotLock;
    private readonly SpoolDirectoryHandle _directory;
    private readonly string _spoolId;
    private readonly int _maxFiles;
    private readonly List<OpenSpoolFile> _files = [];
    private bool _disposed;

    private LocalSubmissionTempSpool(
        SqliteSpoolLedger ledger,
        SubmissionsOptions options,
        ILogger logger,
        SpoolSlotLock slotLock,
        string spoolId,
        int maxFiles,
        string directoryPath,
        SpoolDirectoryHandle directory)
    {
        _ledger = ledger;
        _options = options;
        _logger = logger;
        _slotLock = slotLock;
        _directory = directory;
        _spoolId = spoolId;
        _maxFiles = maxFiles;
        DirectoryPath = directoryPath;
    }

    public string DirectoryPath { get; }

    internal static LocalSubmissionTempSpool Open(
        SqliteSpoolLedger ledger,
        SubmissionsOptions options,
        TimeProvider timeProvider,
        ILogger logger,
        SubmissionRouteKind routeKind,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ledger);
        ArgumentNullException.ThrowIfNull(options);

        if (!ledger.TryEnsureReady(cancellationToken, out _))
        {
            throw SubmissionException.DependencyUnavailable();
        }

        SpoolReservation reservation;
        try
        {
            reservation = ledger.ReserveSpool(routeKind, cancellationToken);
        }
        catch (SqliteException exception)
        {
            logger.LogWarning(exception, "Submission temp spool reservation was rejected by the ledger.");
            throw SubmissionException.DependencyUnavailable();
        }

        SpoolSlotLock? slotLock = null;
        try
        {
            slotLock = ledger.Locks.TryAcquire(
                reservation.LockSlot,
                ResolveLockTimeout(options),
                timeProvider,
                cancellationToken);
            if (slotLock is null)
            {
                throw SubmissionException.DependencyUnavailable();
            }

            var directory = ledger.Security.CreateDirectoryExclusive(ledger.Security.Data, reservation.SpoolId);

            if (!ledger.TransitionToLive(reservation.SpoolId, reservation.RowVersion, cancellationToken))
            {
                directory.Dispose();
                throw SubmissionException.DependencyUnavailable();
            }

            return new LocalSubmissionTempSpool(
                ledger,
                options,
                logger,
                slotLock,
                reservation.SpoolId,
                reservation.MaxFiles,
                directory.AbsolutePath,
                directory);
        }
        catch
        {
            AbandonReservation(ledger, logger, reservation.SpoolId);
            slotLock?.Dispose();
            throw;
        }
    }

    public Task<SpoolWriteHandle> CreateWritableFileAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ObjectDisposedException.ThrowIf(_disposed, this);
        CloseTrackedFiles(cancellationToken);
        if (_files.Count >= _maxFiles)
        {
            throw SubmissionException.FileTooLarge();
        }

        SpoolFileReservation reservation;
        try
        {
            reservation = _ledger.ReserveFile(_spoolId, cancellationToken);
        }
        catch (SqliteException exception)
        {
            _logger.LogWarning(exception, "Submission temp spool file reservation was rejected by the ledger.");
            throw SubmissionException.FileTooLarge();
        }

        var stream = _ledger.Security.CreateFileExclusive(_directory, reservation.OpaqueFileName, bufferSize: 64 * 1024).Stream;
        try
        {
            _ledger.MarkFileWriting(reservation.FileId, cancellationToken);
        }
        catch
        {
            stream.Dispose();
            throw;
        }

        _files.Add(new OpenSpoolFile(reservation.FileId, reservation.OpaqueFileName));
        var path = Path.Combine(DirectoryPath, reservation.OpaqueFileName);
        return Task.FromResult(new SpoolWriteHandle(path, stream));
    }

    public ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return ValueTask.CompletedTask;
        }

        _disposed = true;
        try
        {
            CloseTrackedFiles(CancellationToken.None);
            _ledger.MarkCleanupPending(_spoolId, CancellationToken.None);
            var claim = _ledger.TryClaimForCleanup(
                _spoolId,
                ResolveClaimTimeout(_options),
                CancellationToken.None);
            if (claim is not null)
            {
                CleanupClaimedSpool(
                    _ledger,
                    _options,
                    _logger,
                    _spoolId,
                    _directory,
                    claim,
                    CancellationToken.None);
            }
        }
        catch (Exception exception) when (exception is IOException
            or UnauthorizedAccessException
            or InvalidOperationException
            or SqliteException)
        {
            // Reconciliation owns the retry; the session must not fail on cleanup.
            _logger.LogWarning(exception, "Submission temp spool inline cleanup was deferred to reconciliation.");
        }
        finally
        {
            _directory.Dispose();
            _slotLock.Dispose();
        }

        return ValueTask.CompletedTask;
    }

    /// <summary>
    /// Reclaims abandoned spools: tracked rows first, then untracked directories under the
    /// data root. Every step is bounded so one cycle cannot run long or starve later rows.
    /// </summary>
    internal static TempSpoolReconciliationResult Reconcile(
        SqliteSpoolLedger ledger,
        SubmissionsOptions options,
        TimeSpan maxAge,
        TimeProvider timeProvider,
        CancellationToken cancellationToken,
        ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(ledger);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(logger);

        if (!ledger.TryEnsureReadyForReconciliation(cancellationToken, out _))
        {
            return default;
        }

        var examined = 0;
        var deleted = 0;
        var failed = 0;
        var entriesDeleted = 0;
        var entriesFailed = 0;
        var unknownObserved = 0;
        var cutoff = timeProvider.GetUtcNow() - maxAge;
        var claimTimeout = ResolveClaimTimeout(options);
        var maxRows = Positive(options.TempSpool.MaxCleanupRowsPerCycle, 50);
        var candidates = ledger.ListEligibleCleanup(cutoff, maxRows, cancellationToken);

        try
        {
            foreach (var candidate in candidates)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (deleted >= Positive(options.TempSpool.MaxDeletionsPerCycle, 50))
                {
                    break;
                }

                examined++;
                // A held slot lock means the owning session is still writing. Acquire the OS
                // lock before any SQLite claim so an expired token cannot displace a live owner.
                var slotLock = ledger.Locks.TryAcquire(
                    candidate.LockSlot,
                    TimeSpan.FromMilliseconds(50),
                    timeProvider,
                    cancellationToken);
                if (slotLock is null)
                {
                    continue;
                }

                using (slotLock)
                {
                    var claim = ledger.TryClaimForCleanup(
                        candidate.SpoolId,
                        candidate.LockSlot,
                        candidate.RowVersion,
                        claimTimeout,
                        cancellationToken);
                    if (claim is null)
                    {
                        continue;
                    }

                    try
                    {
                        SpoolDirectoryHandle? directory = null;
                        if (ledger.Security.TryStat(ledger.Security.Data, candidate.SpoolId, out var kind)
                            && kind == SpoolFsEntryKind.Directory)
                        {
                            directory = ledger.Security.OpenDirectory(ledger.Security.Data, candidate.SpoolId);
                        }

                        using (directory)
                        {
                            var outcome = CleanupClaimedSpool(
                                ledger,
                                options,
                                logger,
                                candidate.SpoolId,
                                directory,
                                claim,
                                cancellationToken);
                            entriesDeleted += outcome.EntriesDeleted;
                            entriesFailed += outcome.EntriesFailed;
                            if (outcome.Completed)
                            {
                                deleted++;
                            }
                            else
                            {
                                var failureClaim = outcome.Claim ?? claim;
                                _ = ledger.RecordCleanupFailure(
                                    failureClaim,
                                    ResolveBackoff(options, candidate.FailureCount),
                                    cancellationToken);
                            }
                        }
                    }
                    catch (OperationCanceledException)
                    {
                        throw;
                    }
                    catch (Exception exception) when (exception is IOException
                        or UnauthorizedAccessException
                        or InvalidOperationException
                        or SqliteException)
                    {
                        failed++;
                        logger.LogWarning(exception, "Submission temp spool reconciliation failed for one spool.");
                        _ = ledger.RecordCleanupFailure(
                            claim,
                            ResolveBackoff(options, candidate.FailureCount),
                            cancellationToken);
                    }
                }
            }

            unknownObserved = SweepUnknownEntries(ledger, options, cutoff, cancellationToken, logger);
        }
        catch (OperationCanceledException)
        {
            // Bounded partial work is reported to the caller; a cycle deadline is not a fault.
        }

        return new TempSpoolReconciliationResult(
            examined,
            deleted,
            failed,
            entriesDeleted,
            entriesFailed,
            candidates.Count,
            unknownObserved);
    }

    internal static TimeSpan ResolveSafeAbandonedMaxAge(SubmissionsOptions options)
        => SubmissionsDeadlineCalculator.ResolveMinimumAbandonedAge(options);

    internal static TimeSpan ResolveCleanupCycleDeadline(SubmissionsOptions options)
        => TimeSpan.FromSeconds(Positive(options.TempSpool.CleanupCycleDeadlineSeconds, 120));

    private static SpoolCleanupOutcome CleanupClaimedSpool(
        SqliteSpoolLedger ledger,
        SubmissionsOptions options,
        ILogger logger,
        string spoolId,
        SpoolDirectoryHandle? directory,
        SpoolCleanupClaim claim,
        CancellationToken cancellationToken)
    {
        var current = ledger.TryRenewClaim(claim, ResolveClaimTimeout(options), cancellationToken);
        if (current is null)
        {
            return new SpoolCleanupOutcome(false, 0, 0, claim);
        }

        var maxEntries = Positive(options.TempSpool.MaxFileEntriesPerSpoolPerCycle, 64);
        var listLimit = Math.Max(maxEntries, Positive(options.TempSpool.MaxDeleteEntriesPerDirectory, 256));
        var entries = ledger.ListFiles(spoolId, listLimit, cancellationToken);
        var entriesDeleted = 0;
        var entriesFailed = 0;
        var hitEntryCap = false;

        foreach (var entry in entries)
        {
            cancellationToken.ThrowIfCancellationRequested();
            current = ledger.TryRenewClaim(current, ResolveClaimTimeout(options), cancellationToken);
            if (current is null)
            {
                return new SpoolCleanupOutcome(false, entriesDeleted, entriesFailed, null);
            }

            if (directory is null)
            {
                continue;
            }

            try
            {
                if (ledger.Security.TryStat(directory, entry.OpaqueFileName, out var kind)
                    && kind == SpoolFsEntryKind.File)
                {
                    if (entriesDeleted >= maxEntries)
                    {
                        hitEntryCap = true;
                        break;
                    }

                    ledger.Security.DeleteFile(directory, entry.OpaqueFileName);
                    entriesDeleted++;
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception exception) when (exception is IOException
                or UnauthorizedAccessException
                or InvalidOperationException)
            {
                entriesFailed++;
                logger.LogWarning(exception, "Submission temp spool cleanup could not remove one tracked file.");
            }
        }

        if (entriesFailed > 0 || hitEntryCap || entries.Count >= listLimit)
        {
            current = ledger.TryRenewClaim(current, ResolveClaimTimeout(options), cancellationToken);
            return new SpoolCleanupOutcome(false, entriesDeleted, entriesFailed, current);
        }

        var removed = TryRemoveDirectory(ledger, directory, current, options, cancellationToken, ref entriesDeleted);
        if (!removed.Absent)
        {
            return new SpoolCleanupOutcome(false, entriesDeleted, entriesFailed, removed.Claim);
        }

        current = removed.Claim;
        if (current is null)
        {
            return new SpoolCleanupOutcome(false, entriesDeleted, entriesFailed, null);
        }

        current = ledger.TryRenewClaim(current, ResolveClaimTimeout(options), cancellationToken);
        if (current is null)
        {
            return new SpoolCleanupOutcome(false, entriesDeleted, entriesFailed, null);
        }

        var finalized = ledger.FinalizeDelete(current, cancellationToken);
        return new SpoolCleanupOutcome(finalized, entriesDeleted, entriesFailed, current);
    }

    /// <summary>
    /// Unknown/untracked data entries are never deleted automatically.
    /// They are counted for readiness/alerting and preserved for operator response.
    /// </summary>
    private static int SweepUnknownEntries(
        SqliteSpoolLedger ledger,
        SubmissionsOptions options,
        DateTimeOffset cutoff,
        CancellationToken cancellationToken,
        ILogger logger)
    {
        var budget = Positive(options.TempSpool.MaxDirectoriesPerCycle, 100);
        var unknown = 0;
        foreach (var name in ledger.Security.ListNames(ledger.Security.Data, budget + 1))
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                if (ledger.IsTrackedSpool(name, cancellationToken))
                {
                    continue;
                }

                unknown++;
                logger.LogWarning(
                    "Submission temp spool data root contains an untracked entry that will be preserved until operators respond.");
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception exception) when (exception is IOException
                or UnauthorizedAccessException
                or InvalidOperationException)
            {
                logger.LogWarning(exception, "Submission temp spool could not inspect one data-root entry.");
            }
        }

        _ = cutoff;
        _ = options;
        return unknown;
    }

    private static DirectoryRemoval TryRemoveDirectory(
        SqliteSpoolLedger ledger,
        SpoolDirectoryHandle? directory,
        SpoolCleanupClaim claim,
        SubmissionsOptions options,
        CancellationToken cancellationToken,
        ref int entriesDeleted)
    {
        if (directory is null)
        {
            return new DirectoryRemoval(true, claim);
        }

        var current = ledger.TryRenewClaim(claim, ResolveClaimTimeout(options), cancellationToken);
        if (current is null)
        {
            return new DirectoryRemoval(false, null);
        }

        var budget = Positive(options.TempSpool.MaxDeleteEntriesPerDirectory, 256);
        foreach (var name in ledger.Security.ListNames(directory, budget))
        {
            cancellationToken.ThrowIfCancellationRequested();
            current = ledger.TryRenewClaim(current, ResolveClaimTimeout(options), cancellationToken);
            if (current is null)
            {
                return new DirectoryRemoval(false, null);
            }

            if (!ledger.Security.TryStat(directory, name, out var kind) || kind == SpoolFsEntryKind.Other)
            {
                throw new InvalidOperationException(
                    "The submission temp spool path must not be a reparse point.");
            }

            if (kind == SpoolFsEntryKind.Directory)
            {
                ledger.Security.DeleteDirectory(directory, name);
            }
            else if (kind == SpoolFsEntryKind.File)
            {
                ledger.Security.DeleteFile(directory, name);
            }

            entriesDeleted++;
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (!ledger.Security.DirectoryIsEmpty(directory))
        {
            return new DirectoryRemoval(false, current);
        }

        current = ledger.TryRenewClaim(current, ResolveClaimTimeout(options), cancellationToken);
        if (current is null)
        {
            return new DirectoryRemoval(false, null);
        }

        var directoryName = Path.GetFileName(directory.AbsolutePath);
        ledger.Security.DeleteDirectory(ledger.Security.Data, directoryName);
        return new DirectoryRemoval(true, current);
    }

    /// <summary>
    /// Records the on-disk size of files the parser has finished with. The write handle is
    /// closed by the caller, so sizes are read back here rather than at close time.
    /// </summary>
    private void CloseTrackedFiles(CancellationToken cancellationToken)
    {
        foreach (var file in _files)
        {
            if (file.Closed)
            {
                continue;
            }

            try
            {
                var length = 0L;
                if (_ledger.Security.TryStat(_directory, file.OpaqueFileName, out var kind)
                    && kind == SpoolFsEntryKind.File)
                {
                    using var opened = _ledger.Security.OpenFile(
                        _directory,
                        file.OpaqueFileName,
                        FileAccess.Read,
                        FileShare.ReadWrite | FileShare.Delete);
                    length = opened.Length;
                }

                _ledger.MarkFileClosed(file.FileId, length, cancellationToken);
                file.Closed = true;
            }
            catch (Exception exception) when (exception is IOException
                or UnauthorizedAccessException
                or SqliteException)
            {
                _logger.LogWarning(exception, "Submission temp spool could not record one file size.");
            }
        }
    }

    private static void AbandonReservation(SqliteSpoolLedger ledger, ILogger logger, string spoolId)
    {
        try
        {
            ledger.MarkCleanupPending(spoolId, CancellationToken.None);
        }
        catch (Exception exception) when (exception is InvalidOperationException or SqliteException)
        {
            logger.LogWarning(exception, "Submission temp spool reservation could not be marked for cleanup.");
        }
    }

    private static TimeSpan ResolveClaimTimeout(SubmissionsOptions options)
        => TimeSpan.FromSeconds(Positive(options.TempSpool.CleanupClaimTimeoutSeconds, 120));

    private static TimeSpan ResolveLockTimeout(SubmissionsOptions options)
        => TimeSpan.FromSeconds(Positive(options.TempSpool.LockAcquireTimeoutSeconds, 5));

    private static TimeSpan ResolveBackoff(SubmissionsOptions options, int failureCount)
    {
        var baseSeconds = Positive(options.TempSpool.CleanupBackoffBaseSeconds, 30);
        var maxSeconds = Positive(options.TempSpool.CleanupBackoffMaxSeconds, 3_600);
        var exponent = Math.Min(failureCount, 16);
        var seconds = Math.Min((long)baseSeconds << exponent, maxSeconds);
        return TimeSpan.FromSeconds(seconds);
    }

    private static int Positive(int value, int fallback) => value > 0 ? value : fallback;

    private sealed class OpenSpoolFile(string fileId, string opaqueFileName)
    {
        internal string FileId { get; } = fileId;

        internal string OpaqueFileName { get; } = opaqueFileName;

        internal bool Closed { get; set; }
    }

    private readonly record struct SpoolCleanupOutcome(
        bool Completed,
        int EntriesDeleted,
        int EntriesFailed,
        SpoolCleanupClaim? Claim);

    private readonly record struct DirectoryRemoval(bool Absent, SpoolCleanupClaim? Claim);
}
