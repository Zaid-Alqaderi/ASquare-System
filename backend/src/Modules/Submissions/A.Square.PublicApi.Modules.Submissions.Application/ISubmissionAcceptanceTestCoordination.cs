namespace A.Square.PublicApi.Modules.Submissions.Application;

/// <summary>
/// Optional Integration-test coordination. Production DI does not register an implementation;
/// acceptance/reconciliation paths no-op when absent.
/// </summary>
public interface ISubmissionAcceptanceTestCoordination
{
    void NotifyAfterApplicabilityLock(CancellationToken cancellationToken);

    void NotifyAdvisoryLockAcquired(CancellationToken cancellationToken);

    /// <summary>
    /// Optional barrier before the acceptance DB timeout begins. Production has no implementation.
    /// </summary>
    void AwaitBeforeDatabaseInsert(CancellationToken cancellationToken);

    void NotifyBlobLeaseAcquired(CancellationToken cancellationToken);

    /// <summary>
    /// Optional signal immediately before an advisory lock wait. Production has no implementation.
    /// </summary>
    void NotifyBeforeAdvisoryLock(CancellationToken cancellationToken);

    void AwaitBlobExistenceCheck(CancellationToken cancellationToken);

    void NotifyReconciliationSessionOpening(CancellationToken cancellationToken);

    void AwaitBeforeReconciliationCommit(CancellationToken cancellationToken);

    void AwaitBeforeReconciliationDispose(CancellationToken cancellationToken);

    /// <summary>
    /// When true, the supervisor transport terminate callback stalls on
    /// <see cref="AwaitTransportTerminate"/> until the test releases the barrier.
    /// </summary>
    bool ShouldStallTransportTerminate { get; }

    /// <summary>
    /// Fired after the request/reconciliation thread has disposed the non-owning DbContext and
    /// relinquished the raw transport, before the supervisor terminates it.
    /// </summary>
    void NotifyTransportRelinquished();

    void NotifyTransportTerminateEntered(CancellationToken cancellationToken);

    void AwaitTransportTerminate(CancellationToken cancellationToken);

    /// <summary>
    /// Optional Integration-only fault after the owned transaction is open. Production no-ops.
    /// </summary>
    void MaybeThrowAmbiguousFailure();
}
