namespace A.Square.PublicApi.Modules.Submissions.Application;

public interface IQuarantineBlobStorage
{
    bool SupportsEnumeration { get; }

    string ProviderIdentity { get; }

    string GenerateOpaqueStorageKey();

    Task<StagedBlob> StageAsync(
        Stream content,
        string contentType,
        string sha256Hex,
        string kind,
        string correlationId,
        CancellationToken cancellationToken);

    Task DeleteIdempotentAsync(string storageKey, CancellationToken cancellationToken);

    Task<bool> ExistsAsync(string storageKey, CancellationToken cancellationToken);

    Task<IQuarantineBlobLease> AcquireLeaseAsync(
        string storageKey,
        CancellationToken cancellationToken);

    Task DeleteWhileLeasedAsync(
        IQuarantineBlobLease lease,
        CancellationToken cancellationToken);

    /// <summary>
    /// Fetches exactly one listing page. Callers must not request more than
    /// <c>maxPagesPerCycle</c> pages; this method never prefetches the next page.
    /// </summary>
    Task<QuarantineBlobListPage> ListPageAsync(
        string? continuationToken,
        int pageSize,
        CancellationToken cancellationToken);
}
