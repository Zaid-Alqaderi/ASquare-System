namespace A.Square.PublicApi.Modules.Submissions.Application;

/// <summary>
/// Bounds how many owned database sessions the process may hold at once and owns the finite
/// out-of-band termination of sessions whose outcome cannot be proven. Acceptance and
/// reconciliation are admitted from separate quotas so a burst of public submissions can never
/// consume the capacity reconciliation needs to make progress.
/// </summary>
public interface ISubmissionCleanupSupervisor
{
    /// <summary>
    /// Admits one acceptance session slot. Throws <see cref="SubmissionException.DependencyUnavailable"/>
    /// when the acceptance quota is exhausted or the supervisor stopped accepting reservations.
    /// </summary>
    ValueTask<ISupervisorReservation> ReserveAcceptanceAsync(CancellationToken cancellationToken);

    /// <summary>Admits one reconciliation session slot from the reconciliation quota.</summary>
    ValueTask<ISupervisorReservation> ReserveReconciliationAsync(CancellationToken cancellationToken);

    /// <summary>True when the acceptance partition has no remaining slots.</summary>
    bool IsAcceptanceSaturated { get; }

    /// <summary>True when the reconciliation partition has no remaining slots.</summary>
    bool IsReconciliationSaturated { get; }

    /// <summary>
    /// False once shutdown began or a cleanup job missed its deadline. Readiness must fail closed
    /// while this is false because the process can no longer guarantee bounded session cleanup.
    /// </summary>
    bool IsAcceptingReservations { get; }

    /// <summary>Stops admitting new reservations so in-flight cleanup can drain.</summary>
    void BeginShutdown();
}

/// <summary>
/// A single admitted slot. The reservation is the slot: converting it into a cleanup job can never
/// fail for capacity reasons because the capacity was already admitted.
/// Exactly one of <see cref="Release"/> or <see cref="ConvertToJob"/> settles a reservation.
/// Disposing an unsettled reservation is treated as a lost session and degrades the supervisor.
/// </summary>
public interface ISupervisorReservation : IAsyncDisposable
{
    Guid Id { get; }

    /// <summary>Returns the slot after a proven outcome, when nothing needs out-of-band cleanup.</summary>
    void Release();

    /// <summary>
    /// Hands the session transport to the supervisor, which terminates it under
    /// <paramref name="deadlineUtc"/> and frees the slot afterwards. The transport must already be
    /// stripped of request data; <paramref name="diagnosticCategory"/> is a fixed route label and
    /// must never carry submission content.
    /// </summary>
    void ConvertToJob(
        SupervisorTransportHandle transport,
        SupervisorCleanupState state,
        DateTimeOffset deadlineUtc,
        string diagnosticCategory);
}

/// <summary>What the caller could prove about the database outcome when it handed over the session.</summary>
public enum SupervisorCleanupState
{
    Committed,
    RolledBack,
    Ambiguous,
}
