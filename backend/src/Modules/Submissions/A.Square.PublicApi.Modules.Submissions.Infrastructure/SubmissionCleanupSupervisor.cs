using System.Collections.Concurrent;
using A.Square.PublicApi.Modules.Submissions.Application;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace A.Square.PublicApi.Modules.Submissions.Infrastructure;

/// <summary>
/// Single-process owner of owned-session capacity. Acceptance and reconciliation draw from separate
/// admission limits, and the configured safety margin above both limits is never handed out: it is
/// the headroom that keeps the process below the PostgreSQL connection ceiling while converted
/// cleanup jobs still hold their sessions.
/// </summary>
internal sealed class SubmissionCleanupSupervisor : ISubmissionCleanupSupervisor
{
    private readonly IHostApplicationLifetime _lifetime;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<SubmissionCleanupSupervisor> _logger;
    private readonly ConcurrentDictionary<Guid, Task> _jobs = new();
    private readonly int _maxAcceptanceSessions;
    private readonly int _maxReconciliationSessions;
    private readonly int _safetyMargin;
    private int _acceptanceInUse;
    private int _reconciliationInUse;
    private int _pendingJobs;
    private int _degraded;
    private int _shuttingDown;

    public SubmissionCleanupSupervisor(
        IOptions<SubmissionsOptions> options,
        IHostApplicationLifetime lifetime,
        TimeProvider timeProvider,
        ILogger<SubmissionCleanupSupervisor> logger)
    {
        ArgumentNullException.ThrowIfNull(options);
        _lifetime = lifetime;
        _timeProvider = timeProvider;
        _logger = logger;

        var supervisor = options.Value.Supervisor;
        _maxAcceptanceSessions = supervisor.MaxAcceptanceSessions > 0
            ? supervisor.MaxAcceptanceSessions
            : CleanupSupervisorOptions.DefaultMaxAcceptanceSessions;
        _maxReconciliationSessions = supervisor.MaxReconciliationSessions > 0
            ? supervisor.MaxReconciliationSessions
            : CleanupSupervisorOptions.DefaultMaxReconciliationSessions;
        _safetyMargin = supervisor.SafetyMargin > 0
            ? supervisor.SafetyMargin
            : CleanupSupervisorOptions.DefaultSafetyMargin;
    }

    /// <summary>Total owned sessions the process may open, including the unallocatable safety margin.</summary>
    internal int Capacity => _maxAcceptanceSessions + _maxReconciliationSessions + _safetyMargin;

    internal int AcceptanceInUse => Volatile.Read(ref _acceptanceInUse);

    internal int ReconciliationInUse => Volatile.Read(ref _reconciliationInUse);

    internal int PendingJobs => Volatile.Read(ref _pendingJobs);

    internal bool IsDegraded => Volatile.Read(ref _degraded) == 1;

    public bool IsAcceptanceSaturated => AcceptanceInUse >= _maxAcceptanceSessions;

    public bool IsReconciliationSaturated => ReconciliationInUse >= _maxReconciliationSessions;

    public bool IsAcceptingReservations =>
        Volatile.Read(ref _degraded) == 0 && Volatile.Read(ref _shuttingDown) == 0;

    public ValueTask<ISupervisorReservation> ReserveAcceptanceAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult(Reserve(SupervisorPool.Acceptance));
    }

    public ValueTask<ISupervisorReservation> ReserveReconciliationAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult(Reserve(SupervisorPool.Reconciliation));
    }

    public void BeginShutdown() => Volatile.Write(ref _shuttingDown, 1);

    /// <summary>Waits for converted cleanup jobs to finish within a finite budget.</summary>
    internal async Task DrainAsync(TimeSpan budget, CancellationToken cancellationToken)
    {
        var deadline = _timeProvider.GetUtcNow() + (budget > TimeSpan.Zero ? budget : TimeSpan.FromSeconds(5));
        while (PendingJobs > 0
            && !cancellationToken.IsCancellationRequested
            && _timeProvider.GetUtcNow() < deadline)
        {
            try
            {
                await Task.Delay(TimeSpan.FromMilliseconds(25), cancellationToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }

        if (PendingJobs > 0)
        {
            _logger.LogWarning(
                "Submission cleanup drain ended with {PendingJobCount} session cleanup jobs outstanding.",
                PendingJobs);
        }
    }

    private ISupervisorReservation Reserve(SupervisorPool pool)
    {
        if (!IsAcceptingReservations)
        {
            throw SubmissionException.DependencyUnavailable();
        }

        var admitted = pool == SupervisorPool.Acceptance
            ? TryAdmit(ref _acceptanceInUse, _maxAcceptanceSessions)
            : TryAdmit(ref _reconciliationInUse, _maxReconciliationSessions);
        if (!admitted)
        {
            _logger.LogWarning(
                "Submission cleanup capacity exhausted for {SupervisorPool}.",
                pool);
            throw SubmissionException.DependencyUnavailable();
        }

        return new Reservation(this, pool);
    }

    private static bool TryAdmit(ref int inUse, int limit)
    {
        while (true)
        {
            var current = Volatile.Read(ref inUse);
            if (current >= limit)
            {
                return false;
            }

            if (Interlocked.CompareExchange(ref inUse, current + 1, current) == current)
            {
                return true;
            }
        }
    }

    private void ReleaseSlot(SupervisorPool pool)
    {
        if (pool == SupervisorPool.Acceptance)
        {
            Interlocked.Decrement(ref _acceptanceInUse);
        }
        else
        {
            Interlocked.Decrement(ref _reconciliationInUse);
        }
    }

    private void StartJob(
        Reservation reservation,
        SupervisorTransportHandle transport,
        SupervisorCleanupState state,
        DateTimeOffset deadlineUtc,
        string diagnosticCategory)
    {
        if (!transport.TryTransferToSupervisor())
        {
            // The session cannot be proven to be under supervisor ownership, so the process can no
            // longer guarantee it will be closed. Fail closed instead of leaking it silently.
            Degrade(diagnosticCategory, "transport-ownership-transfer-failed");
            reservation.CompleteJob();
            return;
        }

        Interlocked.Increment(ref _pendingJobs);
        var job = Task.Run(() => RunJobAsync(reservation, transport, state, deadlineUtc, diagnosticCategory));
        _jobs[reservation.Id] = job;
    }

    private async Task RunJobAsync(
        Reservation reservation,
        SupervisorTransportHandle transport,
        SupervisorCleanupState state,
        DateTimeOffset deadlineUtc,
        string diagnosticCategory)
    {
        var deadlineExceeded = false;
        try
        {
            var budget = deadlineUtc - _timeProvider.GetUtcNow();
            if (budget <= TimeSpan.Zero)
            {
                deadlineExceeded = true;
            }
            else
            {
                using var terminateCts = new CancellationTokenSource(budget);
                var terminate = transport.TerminateAsync(terminateCts.Token).AsTask();
                var elapsed = Task.Delay(budget, CancellationToken.None);
                if (await Task.WhenAny(terminate, elapsed).ConfigureAwait(false) == terminate)
                {
                    await terminate.ConfigureAwait(false);
                }
                else
                {
                    // The callback outlived its own token; observe it later so it cannot crash the process.
                    Observe(terminate);
                    deadlineExceeded = true;
                }
            }
        }
        catch (Exception exception)
        {
            deadlineExceeded = true;
            _logger.LogWarning(
                exception,
                "Submission cleanup job failed for {DiagnosticCategory} in state {CleanupState}.",
                diagnosticCategory,
                state);
        }
        finally
        {
            _jobs.TryRemove(reservation.Id, out _);
            Interlocked.Decrement(ref _pendingJobs);
            reservation.CompleteJob();
        }

        if (deadlineExceeded)
        {
            Degrade(diagnosticCategory, "session-cleanup-deadline-exceeded");
        }
    }

    private void Degrade(string diagnosticCategory, string reason)
    {
        var alreadyDegraded = Interlocked.Exchange(ref _degraded, 1) == 1;
        Volatile.Write(ref _shuttingDown, 1);
        if (alreadyDegraded)
        {
            return;
        }

        _logger.LogCritical(
            "Submission acceptance is failing closed after {Reason} for {DiagnosticCategory}; requesting host shutdown.",
            reason,
            diagnosticCategory);
        try
        {
            _lifetime.StopApplication();
        }
        catch (Exception exception)
        {
            _logger.LogCritical(exception, "Host shutdown request failed after submission cleanup degradation.");
        }
    }

    private void ReportLostReservation(Reservation reservation, SupervisorPool pool)
    {
        ReleaseSlot(pool);
        Degrade(pool.ToString(), $"reservation-{reservation.Id:N}-was-never-settled");
    }

    private static void Observe(Task task) =>
        _ = task.ContinueWith(
            static faulted => _ = faulted.Exception,
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);

    private enum SupervisorPool
    {
        Acceptance,
        Reconciliation,
    }

    private sealed class Reservation : ISupervisorReservation
    {
        private const int Reserved = 0;
        private const int Released = 1;
        private const int Converted = 2;
        private const int Completed = 3;
        private const int Lost = 4;

        private readonly SubmissionCleanupSupervisor _supervisor;
        private readonly SupervisorPool _pool;
        private int _state = Reserved;

        internal Reservation(SubmissionCleanupSupervisor supervisor, SupervisorPool pool)
        {
            _supervisor = supervisor;
            _pool = pool;
        }

        public Guid Id { get; } = Guid.NewGuid();

        public void Release()
        {
            if (Interlocked.CompareExchange(ref _state, Released, Reserved) == Reserved)
            {
                _supervisor.ReleaseSlot(_pool);
            }
        }

        public void ConvertToJob(
            SupervisorTransportHandle transport,
            SupervisorCleanupState state,
            DateTimeOffset deadlineUtc,
            string diagnosticCategory)
        {
            ArgumentNullException.ThrowIfNull(transport);
            ArgumentException.ThrowIfNullOrWhiteSpace(diagnosticCategory);
            if (Interlocked.CompareExchange(ref _state, Converted, Reserved) != Reserved)
            {
                throw new InvalidOperationException("The supervisor reservation was already settled.");
            }

            _supervisor.StartJob(this, transport, state, deadlineUtc, diagnosticCategory);
        }

        public ValueTask DisposeAsync()
        {
            if (Interlocked.CompareExchange(ref _state, Lost, Reserved) == Reserved)
            {
                _supervisor.ReportLostReservation(this, _pool);
            }

            return ValueTask.CompletedTask;
        }

        internal void CompleteJob()
        {
            if (Interlocked.CompareExchange(ref _state, Completed, Converted) == Converted)
            {
                _supervisor.ReleaseSlot(_pool);
            }
        }
    }
}

internal sealed class SubmissionCleanupSupervisorHostedService : IHostedService
{
    /// <summary>Matches the minimum session cleanup budget so converted jobs can finish during host stop.</summary>
    internal static readonly TimeSpan DrainBudget = TimeSpan.FromSeconds(15);

    private readonly SubmissionCleanupSupervisor _supervisor;

    public SubmissionCleanupSupervisorHostedService(SubmissionCleanupSupervisor supervisor)
    {
        _supervisor = supervisor;
    }

    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        _supervisor.BeginShutdown();
        await _supervisor.DrainAsync(DrainBudget, cancellationToken);
    }
}
