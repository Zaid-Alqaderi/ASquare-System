namespace A.Square.PublicApi.Modules.Submissions.Application;

/// <summary>
/// Transport-only ownership token for one physical database session. It carries a termination
/// callback and nothing else: no DbContext, no tracked entities, no lease identity, no storage key,
/// and no submission content, so handing it to the supervisor cannot leak request data.
/// Ownership moves RequestOwned -> SupervisorOwned -> Disposed through compare-and-swap, so the
/// request thread and the supervisor can never both own or both terminate the same session.
/// </summary>
public sealed class SupervisorTransportHandle
{
    private const int RequestOwned = 0;
    private const int SupervisorOwned = 1;
    private const int Disposed = 2;

    private readonly Func<CancellationToken, ValueTask> _terminate;
    private int _ownership = RequestOwned;

    public SupervisorTransportHandle(Func<CancellationToken, ValueTask> terminate)
    {
        ArgumentNullException.ThrowIfNull(terminate);
        _terminate = terminate;
    }

    public bool IsSupervisorOwned => Volatile.Read(ref _ownership) == SupervisorOwned;

    public bool IsTerminated => Volatile.Read(ref _ownership) == Disposed;

    /// <summary>
    /// Moves ownership from the request thread to the supervisor. False when the handle was already
    /// transferred or terminated, which the caller must treat as a lost session.
    /// </summary>
    public bool TryTransferToSupervisor() =>
        Interlocked.CompareExchange(ref _ownership, SupervisorOwned, RequestOwned) == RequestOwned;

    /// <summary>
    /// Terminates the transport exactly once, whichever owner reaches it first, and returns false
    /// for every later attempt. Callers must still bound the wait: the callback closes a socket that
    /// may itself be unresponsive.
    /// </summary>
    public async ValueTask<bool> TerminateAsync(CancellationToken cancellationToken)
    {
        if (Interlocked.Exchange(ref _ownership, Disposed) == Disposed)
        {
            return false;
        }

        await _terminate(cancellationToken);
        return true;
    }
}
