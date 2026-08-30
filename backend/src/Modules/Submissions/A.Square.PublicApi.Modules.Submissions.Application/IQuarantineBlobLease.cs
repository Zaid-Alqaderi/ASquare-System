namespace A.Square.PublicApi.Modules.Submissions.Application;

/// <summary>
/// Finite Azure Blob lease handle. The lease identity is never exposed on this contract
/// so it cannot be logged or persisted by callers.
/// </summary>
public interface IQuarantineBlobLease : IAsyncDisposable
{
    string StorageKey { get; }

    /// <summary>True when the holder abandoned the lease to expire after an ambiguous remote delete.</summary>
    bool IsAbandonedUntilExpiry { get; }

    /// <summary>Release after a known outcome. Must not be used after <see cref="AbandonUntilExpiry"/>.</summary>
    Task ReleaseAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Keep lease protection until the finite duration expires. Used when a remote DELETE
    /// times out locally and may still complete.
    /// </summary>
    void AbandonUntilExpiry();
}
