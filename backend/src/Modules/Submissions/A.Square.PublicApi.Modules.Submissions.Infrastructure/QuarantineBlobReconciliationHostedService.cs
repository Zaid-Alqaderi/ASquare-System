using System.Data;
using A.Square.PublicApi.Modules.Submissions.Application;
using A.Square.PublicApi.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace A.Square.PublicApi.Modules.Submissions.Infrastructure;

internal sealed class QuarantineBlobReconciliationHostedService : BackgroundService
{
    private readonly IQuarantineBlobStorage _blobStorage;
    private readonly IAcceptanceDbSessionFactory _sessions;
    private readonly ISubmissionCleanupSupervisor _supervisor;
    private readonly IOptions<SubmissionsOptions> _options;
    private readonly IHostEnvironment _environment;
    private readonly ILogger<QuarantineBlobReconciliationHostedService> _logger;
    private readonly IReferencedStorageKeyLookup? _lookupOverride;
    private readonly ISubmissionAcceptanceTestCoordination? _testCoordination;
    private int _cycleRunning;
    private bool _startupProbeFailed;
    private QuarantineEnumerationCursor _cursor = QuarantineEnumerationCursor.Start;
    private string? _providerIdentity;

    public QuarantineBlobReconciliationHostedService(
        IQuarantineBlobStorage blobStorage,
        IAcceptanceDbSessionFactory sessions,
        ISubmissionCleanupSupervisor supervisor,
        IOptions<SubmissionsOptions> options,
        IHostEnvironment environment,
        ILogger<QuarantineBlobReconciliationHostedService> logger)
        : this(blobStorage, sessions, supervisor, options, environment, logger, lookupOverride: null, testCoordination: null)
    {
    }

    internal QuarantineBlobReconciliationHostedService(
        IQuarantineBlobStorage blobStorage,
        IAcceptanceDbSessionFactory sessions,
        ISubmissionCleanupSupervisor supervisor,
        IOptions<SubmissionsOptions> options,
        IHostEnvironment environment,
        ILogger<QuarantineBlobReconciliationHostedService> logger,
        IReferencedStorageKeyLookup? lookupOverride,
        ISubmissionAcceptanceTestCoordination? testCoordination)
    {
        _blobStorage = blobStorage;
        _sessions = sessions;
        _supervisor = supervisor;
        _options = options;
        _environment = environment;
        _logger = logger;
        _lookupOverride = lookupOverride;
        _testCoordination = testCoordination;
    }

    internal int LastCyclePageRequests { get; private set; }

    internal int LastCycleExamined { get; private set; }

    internal QuarantineEnumerationCursor Cursor => _cursor;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!IsConfiguredForReconciliation())
        {
            _logger.LogInformation("Quarantine blob reconciliation is inactive.");
            return;
        }

        if (_blobStorage is AzureQuarantineBlobStorage azureStorage)
        {
            try
            {
                await azureStorage.VerifyPrivateContainerAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                _startupProbeFailed = true;
                _logger.LogWarning(
                    exception,
                    "Quarantine blob private-container verification failed; reconciliation remains inactive.");
                return;
            }
        }

        var interval = SubmissionsDeadlineCalculator.ResolveQuarantineInterval(_options.Value);
        while (!stoppingToken.IsCancellationRequested)
        {
            await RunCycleAsync(stoppingToken);
            try
            {
                await Task.Delay(interval, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }

    private bool IsConfiguredForReconciliation()
    {
        if (_startupProbeFailed)
        {
            return false;
        }

        if (!_blobStorage.SupportsEnumeration)
        {
            return false;
        }

        return BlobProviderConfiguration.IsConfigured(_options.Value, _environment);
    }

    internal async Task RunCycleAsync(CancellationToken stoppingToken)
    {
        LastCyclePageRequests = 0;
        LastCycleExamined = 0;
        if (!IsConfiguredForReconciliation())
        {
            return;
        }

        if (Interlocked.CompareExchange(ref _cycleRunning, 1, 0) != 0)
        {
            _logger.LogInformation("Skipping overlapping quarantine blob reconciliation cycle.");
            return;
        }

        var examined = 0;
        var deleted = 0;
        var failed = 0;
        var pageRequests = 0;

        try
        {
            if (!SubmissionsDeadlineCalculator.OrphanAgeIsValid(_options.Value))
            {
                _logger.LogWarning(
                    "Quarantine blob reconciliation is misconfigured; minimum orphan age must exceed in-flight deadlines.");
                return;
            }

            ResetCursorIfProviderChanged();

            using var cycleCts = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
            cycleCts.CancelAfter(SubmissionsDeadlineCalculator.ResolveQuarantineCycleTimeout(_options.Value));
            var cycleToken = cycleCts.Token;

            var options = _options.Value;
            var maxCandidates = options.Reconciliation.MaxCandidatesPerCycle is > 0
                ? options.Reconciliation.MaxCandidatesPerCycle
                : 100;
            var maxPages = options.Reconciliation.MaxPagesPerCycle is > 0
                ? options.Reconciliation.MaxPagesPerCycle
                : 10;
            var pageSize = options.Reconciliation.QuarantineBatchSize is > 0
                ? options.Reconciliation.QuarantineBatchSize
                : 100;
            var orphanAgeSeconds = SubmissionsDeadlineCalculator.ResolveMinimumOrphanAgeSeconds(options);
            var cutoff = DateTimeOffset.UtcNow.AddSeconds(-orphanAgeSeconds);

            var wrapped = false;
            var startedFromBeginning = string.IsNullOrEmpty(_cursor.ContinuationToken) && _cursor.PageOffset == 0;
            while (pageRequests < maxPages && examined < maxCandidates && !cycleToken.IsCancellationRequested)
            {
                var fetchToken = _cursor.ContinuationToken;
                var page = await _blobStorage.ListPageAsync(fetchToken, pageSize, cycleToken);
                pageRequests++;
                var stoppedEarly = false;
                for (var index = 0; index < page.Entries.Count; index++)
                {
                    cycleToken.ThrowIfCancellationRequested();
                    if (index < _cursor.PageOffset)
                    {
                        continue;
                    }

                    if (examined >= maxCandidates)
                    {
                        _cursor = new QuarantineEnumerationCursor
                        {
                            ContinuationToken = fetchToken,
                            PageOffset = index,
                        };
                        stoppedEarly = true;
                        break;
                    }

                    examined++;
                    var entry = page.Entries[index];
                    try
                    {
                        if (entry.LastModifiedUtc >= cutoff)
                        {
                            continue;
                        }

                        if (await ReconcileCandidateAsync(entry, cycleToken, stoppingToken))
                        {
                            deleted++;
                        }
                    }
                    catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (OperationCanceledException) when (cycleToken.IsCancellationRequested)
                    {
                        _cursor = new QuarantineEnumerationCursor
                        {
                            ContinuationToken = fetchToken,
                            PageOffset = index,
                        };
                        stoppedEarly = true;
                        break;
                    }
                    catch (ReconciliationCapacityUnavailableException)
                    {
                        _cursor = new QuarantineEnumerationCursor
                        {
                            ContinuationToken = fetchToken,
                            PageOffset = index,
                        };
                        stoppedEarly = true;
                        _logger.LogInformation(
                            "Pausing quarantine blob reconciliation: cleanup session capacity is unavailable.");
                        break;
                    }
                    catch (Exception)
                    {
                        failed++;
                        _logger.LogWarning("Quarantine blob orphan delete failed for one candidate.");
                    }
                }

                if (stoppedEarly)
                {
                    break;
                }

                if (page.EndOfListing)
                {
                    _cursor = QuarantineEnumerationCursor.Start;
                    if (wrapped || startedFromBeginning || page.Entries.Count == 0)
                    {
                        break;
                    }

                    wrapped = true;
                    continue;
                }

                _cursor = new QuarantineEnumerationCursor
                {
                    ContinuationToken = page.ContinuationToken,
                    PageOffset = 0,
                };
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Quarantine blob reconciliation cycle failed.");
        }
        finally
        {
            LastCyclePageRequests = pageRequests;
            LastCycleExamined = examined;
            Interlocked.Exchange(ref _cycleRunning, 0);
            if (examined > 0 || deleted > 0 || failed > 0)
            {
                _logger.LogInformation(
                    "Quarantine blob reconciliation cycle completed. Examined={ExaminedCount} Deleted={DeletedCount} Failed={FailedCount}",
                    examined,
                    deleted,
                    failed);
            }
        }
    }

    private void ResetCursorIfProviderChanged()
    {
        var identity = _blobStorage.ProviderIdentity;
        if (!string.Equals(_providerIdentity, identity, StringComparison.Ordinal))
        {
            _cursor = QuarantineEnumerationCursor.Start;
            _providerIdentity = identity;
        }
    }

    /// <summary>
    /// Reconciles one candidate under a reconciliation slot from the cleanup supervisor. The
    /// reservation is taken before any cleanup-sensitive database session or blob lease. Database
    /// fencing is always resolved before a lease is released; an unknown outcome abandons the
    /// lease and converts the reservation instead of releasing either prematurely.
    /// </summary>
    private async Task<bool> ReconcileCandidateAsync(
        QuarantineBlobCandidate candidate,
        CancellationToken cycleToken,
        CancellationToken stoppingToken)
    {
        ISupervisorReservation reservation;
        try
        {
            reservation = await _supervisor.ReserveReconciliationAsync(cycleToken);
        }
        catch (SubmissionException)
        {
            throw new ReconciliationCapacityUnavailableException();
        }

        var reservationOpen = true;

        AcceptanceDbSession? session = null;
        IDbContextTransaction? transaction = null;
        IQuarantineBlobLease? lease = null;
        var deleteStarted = false;
        var outcomeKnown = false;
        var deleted = false;
        try
        {
            session = await _sessions.CreateReconciliationAsync(cycleToken);
            _testCoordination?.NotifyReconciliationSessionOpening(cycleToken);
            transaction = await session.BeginOwnedTransactionAsync(
                IsolationLevel.ReadCommitted,
                cycleToken);
            await session.ApplyTransactionGuardsAsync(cycleToken);
            _testCoordination?.MaybeThrowAmbiguousFailure();
            await PostgreSqlAdvisoryLocks.AcquireTransactionScopedAsync(
                session.Context,
                StorageKeyAdvisoryLocks.Derive(candidate.StorageKey),
                cycleToken,
                _testCoordination);

            lease = await _blobStorage.AcquireLeaseAsync(candidate.StorageKey, cycleToken);
            _testCoordination?.NotifyBlobLeaseAcquired(cycleToken);

            var lookup = _lookupOverride ?? new EfReferencedStorageKeyLookup(session.Context);
            if (await lookup.IsReferencedAsync(candidate.StorageKey, cycleToken))
            {
                _testCoordination?.AwaitBeforeReconciliationCommit(cycleToken);
                await transaction.CommitAsync(cycleToken);
                outcomeKnown = true;
            }
            else
            {
                using var deleteCts = CancellationTokenSource.CreateLinkedTokenSource(cycleToken, stoppingToken);
                deleteCts.CancelAfter(ResolveDeleteTimeout());
                deleteStarted = true;
                try
                {
                    await _blobStorage.DeleteWhileLeasedAsync(lease, deleteCts.Token);
                }
                catch
                {
                    lease.AbandonUntilExpiry();
                    await ConvertAmbiguousAsync(session, transaction, reservation, lease);
                    reservationOpen = false;
                    session = null;
                    transaction = null;
                    lease = null;
                    return false;
                }

                _testCoordination?.AwaitBeforeReconciliationCommit(cycleToken);
                await transaction.CommitAsync(cycleToken);
                outcomeKnown = true;
                deleted = true;
            }

            _testCoordination?.AwaitBeforeReconciliationDispose(cycleToken);
            if (transaction is not null)
            {
                await AcceptanceFlow.DisposeQuietlyAsync(session, transaction);
                transaction = null;
            }

            if (session is not null)
            {
                await AcceptanceFlow.DisposeQuietlyAsync(session);
                session = null;
            }

            if (lease is not null)
            {
                await QuarantineBlobLeaseAcquisition.ReleaseQuietlyAsync([lease], ResolveLeaseReleaseTimeout());
                lease = null;
            }

            reservation.Release();
            reservationOpen = false;
            return deleted;
        }
        catch (Exception exception) when (exception is not ReconciliationCapacityUnavailableException)
        {
            if (deleteStarted && !outcomeKnown && lease is not null)
            {
                lease.AbandonUntilExpiry();
                await ConvertAmbiguousAsync(session, transaction, reservation, lease);
                reservationOpen = false;
                session = null;
                transaction = null;
                lease = null;
                throw;
            }

            _testCoordination?.AwaitBeforeReconciliationDispose(cycleToken);
            await RollbackKnownAsync(session, transaction, cycleToken);
            transaction = null;
            if (session is not null)
            {
                await AcceptanceFlow.DisposeQuietlyAsync(session);
                session = null;
            }

            if (lease is not null)
            {
                await QuarantineBlobLeaseAcquisition.ReleaseQuietlyAsync([lease], ResolveLeaseReleaseTimeout());
                lease = null;
            }

            reservation.Release();
            reservationOpen = false;
            throw;
        }
        finally
        {
            if (reservationOpen && session is not null)
            {
                if (lease is not null)
                {
                    try
                    {
                        lease.AbandonUntilExpiry();
                    }
                    catch
                    {
                    }
                }

                await ConvertAmbiguousAsync(session, transaction, reservation, lease);
            }
            else if (lease is not null)
            {
                try
                {
                    lease.AbandonUntilExpiry();
                }
                catch
                {
                }

                try
                {
                    await lease.DisposeAsync();
                }
                catch
                {
                }
            }
        }
    }

    private async Task ConvertAmbiguousAsync(
        AcceptanceDbSession? session,
        IDbContextTransaction? transaction,
        ISupervisorReservation reservation,
        IQuarantineBlobLease? lease)
    {
        _ = transaction;
        if (lease is not null)
        {
            await AcceptanceFlow.AbandonLeasesAsync([lease]);
        }

        if (session is not null)
        {
            session.MarkNonReusable();
            reservation.ConvertToJob(
                session.ReleaseTransportOwnership(),
                SupervisorCleanupState.Ambiguous,
                DateTimeOffset.UtcNow.Add(ResolveSessionCleanupBudget()),
                "quarantine-reconciliation");
            return;
        }

        reservation.Release();
    }

    private static async Task RollbackKnownAsync(
        AcceptanceDbSession? session,
        IDbContextTransaction? transaction,
        CancellationToken cancellationToken)
    {
        if (session is null)
        {
            return;
        }

        try
        {
            if (transaction is not null)
            {
                await transaction.RollbackAsync(cancellationToken);
            }

            session.DetachTracked();
        }
        catch
        {
            session.MarkNonReusable();
        }
    }

    private TimeSpan ResolveSessionCleanupBudget()
    {
        var seconds = _options.Value.Acceptance.DbTimeoutSeconds is > 0
            ? _options.Value.Acceptance.DbTimeoutSeconds.Value
            : SubmissionsDeadlineCalculator.DefaultDbAcceptanceTimeoutSeconds;
        var configured = TimeSpan.FromSeconds(seconds);
        return configured > TimeSpan.FromSeconds(15) ? configured : TimeSpan.FromSeconds(15);
    }

    private TimeSpan ResolveDeleteTimeout() =>
        TimeSpan.FromSeconds(
            _options.Value.Blob.DeleteTimeoutSeconds is > 0
                ? _options.Value.Blob.DeleteTimeoutSeconds.Value
                : SubmissionsDeadlineCalculator.DefaultBlobDeleteTimeoutSeconds);

    private TimeSpan ResolveLeaseReleaseTimeout() =>
        TimeSpan.FromSeconds(
            _options.Value.Blob.LeaseReleaseTimeoutSeconds is > 0
                ? _options.Value.Blob.LeaseReleaseTimeoutSeconds.Value
                : SubmissionsDeadlineCalculator.DefaultBlobLeaseReleaseTimeoutSeconds);

    private static async Task DisposeQuietlyAsync(IDbContextTransaction transaction)
    {
        try
        {
            await transaction.DisposeAsync();
        }
        catch
        {
            // The transaction already reached a proven outcome; disposal failures are inert.
        }
    }

    private sealed class ReconciliationCapacityUnavailableException : Exception
    {
    }
}
