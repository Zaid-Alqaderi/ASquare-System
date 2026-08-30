using A.Square.PublicApi.Modules.Submissions.Application;

namespace A.Square.PublicApi.IntegrationTests;

internal sealed class TestBlobLease : IQuarantineBlobLease
{
    private int _abandoned;
    private int _released;
    private int _releaseCalls;

    public TestBlobLease(string storageKey, TimeSpan? releaseDelay = null)
    {
        StorageKey = storageKey;
        ReleaseDelay = releaseDelay ?? TimeSpan.Zero;
    }

    public string StorageKey { get; }

    public TimeSpan ReleaseDelay { get; }

    public bool IsAbandonedUntilExpiry => Volatile.Read(ref _abandoned) == 1;

    public int ReleaseCallCount => Volatile.Read(ref _releaseCalls);

    public void AbandonUntilExpiry() => Volatile.Write(ref _abandoned, 1);

    public async Task ReleaseAsync(CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _releaseCalls);
        if (IsAbandonedUntilExpiry || Interlocked.Exchange(ref _released, 1) == 1)
        {
            return;
        }

        if (ReleaseDelay > TimeSpan.Zero)
        {
            await Task.Delay(ReleaseDelay, cancellationToken);
        }

        cancellationToken.ThrowIfCancellationRequested();
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}

internal static class InMemoryBlobListing
{
    public static QuarantineBlobListPage CreatePage(
        IReadOnlyDictionary<string, DateTimeOffset> items,
        string? continuationToken,
        int pageSize)
    {
        var effectivePageSize = Math.Clamp(pageSize, 1, 1000);
        var ordered = items
            .OrderBy(item => item.Key, StringComparer.Ordinal)
            .ToArray();
        var start = 0;
        if (!string.IsNullOrWhiteSpace(continuationToken)
            && (!int.TryParse(continuationToken, out start) || start < 0))
        {
            start = ordered.Length;
        }

        if (start >= ordered.Length)
        {
            return new QuarantineBlobListPage
            {
                Entries = [],
                ContinuationToken = null,
                EndOfListing = true,
            };
        }

        var slice = ordered
            .Skip(start)
            .Take(effectivePageSize)
            .Select(item => new QuarantineBlobCandidate
            {
                StorageKey = item.Key,
                LastModifiedUtc = item.Value,
            })
            .ToArray();
        var next = start + slice.Length;
        var end = next >= ordered.Length;
        return new QuarantineBlobListPage
        {
            Entries = slice,
            ContinuationToken = end ? null : next.ToString(),
            EndOfListing = end,
        };
    }
}
