using A.Square.PublicApi.Modules.Submissions.Application;

namespace A.Square.PublicApi.Modules.Submissions.Infrastructure;

internal sealed class UnconfiguredQuarantineBlobStorage : IQuarantineBlobStorage
{
    public bool SupportsEnumeration => false;

    public string ProviderIdentity => "unconfigured";

    public string GenerateOpaqueStorageKey() => Guid.NewGuid().ToString("N");

    public Task<StagedBlob> StageAsync(
        Stream content,
        string contentType,
        string sha256Hex,
        string kind,
        string correlationId,
        CancellationToken cancellationToken)
    {
        _ = (content, contentType, sha256Hex, kind, correlationId, cancellationToken);
        throw SubmissionException.DependencyUnavailable();
    }

    public Task DeleteIdempotentAsync(string storageKey, CancellationToken cancellationToken)
    {
        _ = (storageKey, cancellationToken);
        return Task.CompletedTask;
    }

    public Task<bool> ExistsAsync(string storageKey, CancellationToken cancellationToken)
    {
        _ = (storageKey, cancellationToken);
        throw SubmissionException.DependencyUnavailable();
    }

    public Task<IQuarantineBlobLease> AcquireLeaseAsync(
        string storageKey,
        CancellationToken cancellationToken)
    {
        _ = (storageKey, cancellationToken);
        throw SubmissionException.DependencyUnavailable();
    }

    public Task DeleteWhileLeasedAsync(
        IQuarantineBlobLease lease,
        CancellationToken cancellationToken)
    {
        _ = (lease, cancellationToken);
        throw SubmissionException.DependencyUnavailable();
    }

    public Task<QuarantineBlobListPage> ListPageAsync(
        string? continuationToken,
        int pageSize,
        CancellationToken cancellationToken)
    {
        _ = (continuationToken, pageSize, cancellationToken);
        return Task.FromResult(
            new QuarantineBlobListPage
            {
                Entries = [],
                ContinuationToken = null,
                EndOfListing = true,
            });
    }
}
