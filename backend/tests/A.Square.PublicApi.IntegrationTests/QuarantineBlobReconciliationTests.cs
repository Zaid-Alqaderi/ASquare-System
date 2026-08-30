using System.Reflection;
using A.Square.PublicApi.Modules.Submissions.Application;
using A.Square.PublicApi.Modules.Submissions.Infrastructure;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace A.Square.PublicApi.IntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class QuarantineBlobReconciliationTests
{
    private readonly PostgreSqlFixture _fixture;

    public QuarantineBlobReconciliationTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Process_termination_after_staging_leaves_recoverable_orphan()
    {
        var blob = new FakeReconBlobStorage();
        var lookup = new FakeReferencedLookup();
        var orphanKey = "terminated-staging";
        blob.AddCandidate(orphanKey, DateTimeOffset.UtcNow.AddHours(-3));
        var service = CreateService(blob, lookup);

        await InvokeCycleAsync(service, CancellationToken.None);

        Assert.Contains(orphanKey, blob.DeletedKeys);
    }

    [Fact]
    public async Task Failed_compensation_orphan_is_deleted_on_later_cycle()
    {
        var blob = new FakeReconBlobStorage();
        var lookup = new FakeReferencedLookup();
        var orphanKey = "orphan-one";
        blob.AddCandidate(orphanKey, DateTimeOffset.UtcNow.AddHours(-2));
        var service = CreateService(blob, lookup);

        await InvokeCycleAsync(service, CancellationToken.None);

        Assert.Contains(orphanKey, blob.DeletedKeys);
    }

    [Fact]
    public async Task Referenced_blobs_are_never_deleted()
    {
        var blob = new FakeReconBlobStorage();
        var lookup = new FakeReferencedLookup();
        var referencedKey = "referenced-key";
        blob.AddCandidate(referencedKey, DateTimeOffset.UtcNow.AddHours(-2));
        lookup.Referenced.Add(referencedKey);
        var service = CreateService(blob, lookup);

        await InvokeCycleAsync(service, CancellationToken.None);

        Assert.DoesNotContain(referencedKey, blob.DeletedKeys);
    }

    [Fact]
    public async Task Recently_staged_blobs_are_never_deleted()
    {
        var blob = new FakeReconBlobStorage();
        var lookup = new FakeReferencedLookup();
        var recentKey = "recent-key";
        blob.AddCandidate(recentKey, DateTimeOffset.UtcNow.AddMinutes(-1));
        var service = CreateService(blob, lookup);

        await InvokeCycleAsync(service, CancellationToken.None);

        Assert.DoesNotContain(recentKey, blob.DeletedKeys);
    }

    [Fact]
    public async Task Partial_multi_file_compensation_reconciles_remaining_orphans()
    {
        var blob = new FakeReconBlobStorage();
        var lookup = new FakeReferencedLookup();
        blob.AddCandidate("first", DateTimeOffset.UtcNow.AddHours(-2));
        blob.AddCandidate("second", DateTimeOffset.UtcNow.AddHours(-2));
        lookup.Referenced.Add("first");
        var service = CreateService(blob, lookup);

        await InvokeCycleAsync(service, CancellationToken.None);

        Assert.DoesNotContain("first", blob.DeletedKeys);
        Assert.Contains("second", blob.DeletedKeys);
    }

    [Fact]
    public async Task Delete_failure_is_retried_on_later_cycle()
    {
        var blob = new FakeReconBlobStorage();
        var lookup = new FakeReferencedLookup();
        var orphanKey = "retry-key";
        blob.AddCandidate(orphanKey, DateTimeOffset.UtcNow.AddHours(-2));
        blob.FailDeleteOnce.Add(orphanKey);
        var service = CreateService(blob, lookup);

        await InvokeCycleAsync(service, CancellationToken.None);
        Assert.Empty(blob.DeletedKeys);

        await InvokeCycleAsync(service, CancellationToken.None);
        Assert.Contains(orphanKey, blob.DeletedKeys);
    }

    [Fact]
    public async Task Restarted_service_runs_cycles_again()
    {
        var blob = new FakeReconBlobStorage();
        var lookup = new FakeReferencedLookup();
        var orphanKey = "restart-key";
        blob.AddCandidate(orphanKey, DateTimeOffset.UtcNow.AddHours(-2));
        var first = CreateService(blob, lookup);
        await InvokeCycleAsync(first, CancellationToken.None);
        Assert.Contains(orphanKey, blob.DeletedKeys);

        blob.DeletedKeys.Clear();
        blob.AddCandidate("after-restart", DateTimeOffset.UtcNow.AddHours(-2));
        var second = CreateService(blob, lookup);
        await InvokeCycleAsync(second, CancellationToken.None);
        Assert.Contains("after-restart", blob.DeletedKeys);
    }

    [Fact]
    public async Task Concurrent_cycles_do_not_overlap()
    {
        var blob = new FakeReconBlobStorage { SlowDelete = TimeSpan.FromMilliseconds(200) };
        var lookup = new FakeReferencedLookup();
        blob.AddCandidate("slow", DateTimeOffset.UtcNow.AddHours(-2));
        var capture = new SubmissionLogCapture();
        using var loggerFactory = LoggerFactory.Create(builder =>
            builder.AddProvider(new SubmissionLogCaptureProvider(capture)));
        var logger = loggerFactory.CreateLogger<QuarantineBlobReconciliationHostedService>();

        var serviceWithLogger = CleanupSupervisorTestRegistration.CreateReconciliationService(
            blob,
            _fixture.ConnectionString,
            CreateOptions(),
            new FakeHostEnvironment(),
            lookup,
            logger: logger);

        var first = InvokeCycleAsync(serviceWithLogger, CancellationToken.None);
        var second = InvokeCycleAsync(serviceWithLogger, CancellationToken.None);
        await Task.WhenAll(first, second);

        Assert.Contains(
            capture.Messages,
            message => message.Contains("Skipping overlapping quarantine blob reconciliation cycle.", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Reconciliation_logs_do_not_contain_sensitive_values()
    {
        const string sensitiveKey = "deadbeefdeadbeefdeadbeefdeadbeef";
        var blob = new FakeReconBlobStorage();
        var lookup = new FakeReferencedLookup();
        blob.AddCandidate(sensitiveKey, DateTimeOffset.UtcNow.AddHours(-2));
        var capture = new SubmissionLogCapture();
        using var loggerFactory = LoggerFactory.Create(builder =>
            builder.AddProvider(new SubmissionLogCaptureProvider(capture)));
        var logger = loggerFactory.CreateLogger<QuarantineBlobReconciliationHostedService>();
        var service = CleanupSupervisorTestRegistration.CreateReconciliationService(
            blob,
            _fixture.ConnectionString,
            CreateOptions(),
            new FakeHostEnvironment(),
            lookup,
            logger: logger);

        await InvokeCycleAsync(service, CancellationToken.None);

        foreach (var message in capture.Messages)
        {
            Assert.DoesNotContain(sensitiveKey, message, StringComparison.Ordinal);
            Assert.DoesNotContain("@", message, StringComparison.Ordinal);
        }
    }

    private QuarantineBlobReconciliationHostedService CreateService(
        FakeReconBlobStorage blob,
        FakeReferencedLookup lookup) =>
        CleanupSupervisorTestRegistration.CreateReconciliationService(
            blob,
            _fixture.ConnectionString,
            CreateOptions(),
            new FakeHostEnvironment(),
            lookup);

    private static SubmissionsOptions CreateOptions() =>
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
            Acceptance =
            {
                DbTimeoutSeconds = 10,
            },
            Reconciliation =
            {
                MinimumOrphanAgeSeconds = 900,
                QuarantineBatchSize = 100,
                MaxCandidatesPerCycle = 100,
                MaxPagesPerCycle = 10,
            },
        };

    private static async Task InvokeCycleAsync(
        QuarantineBlobReconciliationHostedService service,
        CancellationToken cancellationToken)
    {
        var method = typeof(QuarantineBlobReconciliationHostedService).GetMethod(
            "RunCycleAsync",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(method);
        await (Task)method.Invoke(service, [cancellationToken])!;
    }

    private sealed class FakeReconBlobStorage : IQuarantineBlobStorage
    {
        private readonly Dictionary<string, DateTimeOffset> _candidates = new(StringComparer.Ordinal);

        public bool SupportsEnumeration => true;

        public string ProviderIdentity => "fake-recon";

        public HashSet<string> DeletedKeys { get; } = new(StringComparer.Ordinal);

        public HashSet<string> FailDeleteOnce { get; } = new(StringComparer.Ordinal);

        public TimeSpan SlowDelete { get; set; }

        public TestBlobLease? LastLease { get; private set; }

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

        public async Task DeleteIdempotentAsync(string storageKey, CancellationToken cancellationToken)
        {
            if (SlowDelete > TimeSpan.Zero)
            {
                await Task.Delay(SlowDelete, cancellationToken);
            }

            if (FailDeleteOnce.Remove(storageKey))
            {
                throw new InvalidOperationException("forced delete failure");
            }

            DeletedKeys.Add(storageKey);
            _candidates.Remove(storageKey);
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

            LastLease = new TestBlobLease(storageKey);
            return Task.FromResult<IQuarantineBlobLease>(LastLease);
        }

        public async Task DeleteWhileLeasedAsync(IQuarantineBlobLease lease, CancellationToken cancellationToken)
        {
            if (SlowDelete > TimeSpan.Zero)
            {
                await Task.Delay(SlowDelete, cancellationToken);
            }

            if (FailDeleteOnce.Remove(lease.StorageKey))
            {
                throw new InvalidOperationException("forced delete failure");
            }

            DeletedKeys.Add(lease.StorageKey);
            _candidates.Remove(lease.StorageKey);
        }

        public Task<QuarantineBlobListPage> ListPageAsync(
            string? continuationToken,
            int pageSize,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(InMemoryBlobListing.CreatePage(_candidates, continuationToken, pageSize));
        }
    }

    private sealed class FakeReferencedLookup : IReferencedStorageKeyLookup
    {
        public HashSet<string> Referenced { get; } = new(StringComparer.Ordinal);

        public Task<bool> IsReferencedAsync(string storageKey, CancellationToken cancellationToken) =>
            Task.FromResult(Referenced.Contains(storageKey));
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
