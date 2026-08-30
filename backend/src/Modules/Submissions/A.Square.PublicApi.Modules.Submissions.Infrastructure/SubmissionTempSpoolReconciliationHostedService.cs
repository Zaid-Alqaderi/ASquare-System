using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace A.Square.PublicApi.Modules.Submissions.Infrastructure;

internal sealed class SubmissionTempSpoolReconciliationHostedService : BackgroundService
{
    private readonly SqliteSpoolLedger _ledger;
    private readonly IOptions<SubmissionsOptions> _options;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<SubmissionTempSpoolReconciliationHostedService> _logger;
    private int _cycleRunning;

    public SubmissionTempSpoolReconciliationHostedService(
        SqliteSpoolLedger ledger,
        IOptions<SubmissionsOptions> options,
        TimeProvider timeProvider,
        ILogger<SubmissionTempSpoolReconciliationHostedService> logger)
    {
        _ledger = ledger;
        _options = options;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = SubmissionsDeadlineCalculator.ResolveTempSpoolInterval(_options.Value);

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

    internal Task RunCycleAsync(CancellationToken stoppingToken)
    {
        if (Interlocked.CompareExchange(ref _cycleRunning, 1, 0) != 0)
        {
            _logger.LogDebug("Skipping overlapping submission temp spool reconciliation cycle.");
            return Task.CompletedTask;
        }

        try
        {
            var options = _options.Value;
            using var cycleCts = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
            cycleCts.CancelAfter(ResolveCycleTimeout(options));

            var result = LocalSubmissionTempSpool.Reconcile(
                _ledger,
                options,
                LocalSubmissionTempSpool.ResolveSafeAbandonedMaxAge(options),
                _timeProvider,
                cycleCts.Token,
                _logger);
            _ledger.Compact(cycleCts.Token);

            if (result.Examined > 0 || result.Deleted > 0 || result.Failed > 0 || result.UnknownEntriesObserved > 0)
            {
                _logger.LogInformation(
                    "Submission temp spool reconciliation cycle completed. Examined={ExaminedCount} Deleted={DeletedCount} Failed={FailedCount} Untracked={UntrackedCount}",
                    result.Examined,
                    result.Deleted,
                    result.Failed,
                    result.UnknownEntriesObserved);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogWarning(
                exception,
                "Submission temp spool reconciliation cycle failed.");
        }
        finally
        {
            Interlocked.Exchange(ref _cycleRunning, 0);
        }

        return Task.CompletedTask;
    }

    /// <summary>Uses the tighter of the legacy cycle timeout and the ledger cleanup deadline.</summary>
    private static TimeSpan ResolveCycleTimeout(SubmissionsOptions options)
    {
        var legacy = SubmissionsDeadlineCalculator.ResolveTempSpoolCycleTimeout(options);
        var cleanup = LocalSubmissionTempSpool.ResolveCleanupCycleDeadline(options);
        return legacy < cleanup ? legacy : cleanup;
    }
}
