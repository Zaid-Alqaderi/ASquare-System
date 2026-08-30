using System.Reflection;
using A.Square.PublicApi.Modules.Submissions.Application;
using A.Square.PublicApi.Modules.Submissions.Infrastructure;
using Microsoft.Extensions.Hosting;

namespace A.Square.PublicApi.IntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class ReconciliationBoundedCycleTests
{
    private readonly PostgreSqlFixture _fixture;

    public ReconciliationBoundedCycleTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task MaxCandidatesPerCycle_stops_early_and_later_cycle_progresses()
    {
        var blob = new PagingReconBlobStorage();
        var lookup = new EmptyReferencedLookup();
        for (var i = 0; i < 5; i++)
        {
            blob.AddCandidate($"cand-{i:D2}", DateTimeOffset.UtcNow.AddHours(-2));
        }

        var options = CreateOptions(maxCandidates: 2, maxPages: 10, pageSize: 100);
        var service = CreateService(blob, lookup, options);

        await InvokeCycleAsync(service);
        Assert.Equal(2, blob.DeletedKeys.Count);

        await InvokeCycleAsync(service);
        Assert.Equal(4, blob.DeletedKeys.Count);

        await InvokeCycleAsync(service);
        Assert.Equal(5, blob.DeletedKeys.Count);
    }

    [Fact]
    public async Task MaxPagesPerCycle_stops_early_and_later_cycle_progresses()
    {
        var blob = new PagingReconBlobStorage();
        var lookup = new EmptyReferencedLookup();
        for (var i = 0; i < 6; i++)
        {
            blob.AddCandidate($"page-{i:D2}", DateTimeOffset.UtcNow.AddHours(-2));
        }

        var options = CreateOptions(maxCandidates: 100, maxPages: 1, pageSize: 2);
        var service = CreateService(blob, lookup, options);

        await InvokeCycleAsync(service);
        Assert.Equal(2, blob.DeletedKeys.Count);

        await InvokeCycleAsync(service);
        Assert.Equal(4, blob.DeletedKeys.Count);

        await InvokeCycleAsync(service);
        Assert.Equal(6, blob.DeletedKeys.Count);
    }

    [Fact]
    public async Task Quarantine_overlapping_cycle_is_skipped()
    {
        var blob = new BlockingReconBlobStorage();
        var lookup = new EmptyReferencedLookup();
        blob.AddCandidate("overlap-01", DateTimeOffset.UtcNow.AddHours(-2));
        var options = CreateOptions(maxCandidates: 10, maxPages: 10, pageSize: 100);
        var service = CreateService(blob, lookup, options);

        var first = InvokeCycleAsync(service);
        Assert.True(blob.EnumerateStarted.Wait(TimeSpan.FromSeconds(30)));
        await InvokeCycleAsync(service);
        blob.EnumerateContinue.Set();
        await first;
        Assert.Equal(1, blob.DeleteCount);
    }

    [Fact]
    public async Task Referenced_prefix_does_not_starve_later_orphan_across_cycles()
    {
        var blob = new PagingReconBlobStorage();
        var lookup = new SetReferencedLookup();
        var aged = DateTimeOffset.UtcNow.AddHours(-2);
        for (var i = 0; i < 5; i++)
        {
            var key = $"aaa-ref-{i:D2}";
            blob.AddCandidate(key, aged);
            lookup.Referenced.Add(key);
        }

        blob.AddCandidate("zzz-orphan", aged);
        var options = CreateOptions(maxCandidates: 2, maxPages: 1, pageSize: 10);
        var service = CreateService(blob, lookup, options);

        await InvokeCycleAsync(service);
        Assert.Empty(blob.DeletedKeys);
        Assert.Equal(1, blob.ListPageCount);

        await InvokeCycleAsync(service);
        Assert.Empty(blob.DeletedKeys);

        await InvokeCycleAsync(service);
        Assert.Contains("zzz-orphan", blob.DeletedKeys);
        Assert.Equal(3, blob.ListPageCount);
    }

    private QuarantineBlobReconciliationHostedService CreateService(
        IQuarantineBlobStorage blob,
        IReferencedStorageKeyLookup lookup,
        SubmissionsOptions options) =>
        CleanupSupervisorTestRegistration.CreateReconciliationService(
            blob,
            _fixture.ConnectionString,
            options,
            new FakeHostEnvironment(),
            lookup);

    private static SubmissionsOptions CreateOptions(int maxCandidates, int maxPages, int pageSize) =>
        new()
        {
            Blob =
            {
                ServiceUri = "https://example.blob.core.windows.net",
                ContainerName = AzureQuarantineBlobStorage.ContainerName,
                UseDevelopmentEmulator = true,
            },
            Multipart =
            {
                MultipartBodyTimeoutSeconds = 30,
                MaxInFlightRequestBodySeconds = 30,
            },
            Acceptance = { DbTimeoutSeconds = 10 },
            Reconciliation =
            {
                MinimumOrphanAgeSeconds = 900,
                QuarantineBatchSize = pageSize,
                MaxCandidatesPerCycle = maxCandidates,
                MaxPagesPerCycle = maxPages,
            },
        };

    private static async Task InvokeCycleAsync(QuarantineBlobReconciliationHostedService service)
    {
        var method = typeof(QuarantineBlobReconciliationHostedService).GetMethod(
            "RunCycleAsync",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(method);
        await (Task)method.Invoke(service, [CancellationToken.None])!;
    }

    private sealed class PagingReconBlobStorage : IQuarantineBlobStorage
    {
        private readonly Dictionary<string, DateTimeOffset> _candidates = new(StringComparer.Ordinal);

        public bool SupportsEnumeration => true;

        public string ProviderIdentity => "paging-test";

        public HashSet<string> DeletedKeys { get; } = new(StringComparer.Ordinal);

        public int ListPageCount { get; private set; }

        public void AddCandidate(string key, DateTimeOffset lastModifiedUtc) =>
            _candidates[key] = lastModifiedUtc;

        public string GenerateOpaqueStorageKey() => Guid.NewGuid().ToString("N");

        public Task<StagedBlob> StageAsync(
            Stream content,
            string contentType,
            string sha256Hex,
            string kind,
            string correlationId,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task DeleteIdempotentAsync(string storageKey, CancellationToken cancellationToken)
        {
            DeletedKeys.Add(storageKey);
            _candidates.Remove(storageKey);
            return Task.CompletedTask;
        }

        public Task<bool> ExistsAsync(string storageKey, CancellationToken cancellationToken)
        {
            _ = cancellationToken;
            return Task.FromResult(_candidates.ContainsKey(storageKey));
        }

        public Task<IQuarantineBlobLease> AcquireLeaseAsync(
            string storageKey,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!_candidates.ContainsKey(storageKey))
            {
                throw SubmissionException.DependencyUnavailable();
            }

            return Task.FromResult<IQuarantineBlobLease>(new TestBlobLease(storageKey));
        }

        public Task DeleteWhileLeasedAsync(IQuarantineBlobLease lease, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            DeletedKeys.Add(lease.StorageKey);
            _candidates.Remove(lease.StorageKey);
            return Task.CompletedTask;
        }

        public Task<QuarantineBlobListPage> ListPageAsync(
            string? continuationToken,
            int pageSize,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ListPageCount++;
            return Task.FromResult(InMemoryBlobListing.CreatePage(_candidates, continuationToken, pageSize));
        }
    }

    private sealed class BlockingReconBlobStorage : IQuarantineBlobStorage
    {
        private readonly Dictionary<string, DateTimeOffset> _candidates = new(StringComparer.Ordinal);

        public bool SupportsEnumeration => true;

        public string ProviderIdentity => "blocking-test";

        public ManualResetEventSlim EnumerateStarted { get; } = new(false);

        public ManualResetEventSlim EnumerateContinue { get; } = new(false);

        public int DeleteCount { get; private set; }

        public void AddCandidate(string key, DateTimeOffset lastModifiedUtc) =>
            _candidates[key] = lastModifiedUtc;

        public string GenerateOpaqueStorageKey() => Guid.NewGuid().ToString("N");

        public Task<StagedBlob> StageAsync(
            Stream content,
            string contentType,
            string sha256Hex,
            string kind,
            string correlationId,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task DeleteIdempotentAsync(string storageKey, CancellationToken cancellationToken)
        {
            DeleteCount++;
            _candidates.Remove(storageKey);
            return Task.CompletedTask;
        }

        public Task<bool> ExistsAsync(string storageKey, CancellationToken cancellationToken)
        {
            _ = cancellationToken;
            return Task.FromResult(_candidates.ContainsKey(storageKey));
        }

        public Task<IQuarantineBlobLease> AcquireLeaseAsync(
            string storageKey,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult<IQuarantineBlobLease>(new TestBlobLease(storageKey));
        }

        public Task DeleteWhileLeasedAsync(IQuarantineBlobLease lease, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            DeleteCount++;
            _candidates.Remove(lease.StorageKey);
            return Task.CompletedTask;
        }

        public async Task<QuarantineBlobListPage> ListPageAsync(
            string? continuationToken,
            int pageSize,
            CancellationToken cancellationToken)
        {
            _ = continuationToken;
            _ = pageSize;
            EnumerateStarted.Set();
            while (!EnumerateContinue.IsSet)
            {
                cancellationToken.ThrowIfCancellationRequested();
                await Task.Delay(20, cancellationToken);
            }

            return InMemoryBlobListing.CreatePage(_candidates, continuationToken: null, pageSize: 100);
        }
    }

    private sealed class SetReferencedLookup : IReferencedStorageKeyLookup
    {
        public HashSet<string> Referenced { get; } = new(StringComparer.Ordinal);

        public Task<bool> IsReferencedAsync(string storageKey, CancellationToken cancellationToken) =>
            Task.FromResult(Referenced.Contains(storageKey));
    }

    private sealed class EmptyReferencedLookup : IReferencedStorageKeyLookup
    {
        public Task<bool> IsReferencedAsync(string storageKey, CancellationToken cancellationToken) =>
            Task.FromResult(false);
    }

    private sealed class FakeHostEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;

        public string ApplicationName { get; set; } = "test";

        public string ContentRootPath { get; set; } = ".";

        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } =
            new Microsoft.Extensions.FileProviders.NullFileProvider();
    }
}
