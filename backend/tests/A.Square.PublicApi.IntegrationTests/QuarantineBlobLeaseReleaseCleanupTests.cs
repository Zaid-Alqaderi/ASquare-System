using A.Square.PublicApi.Modules.Submissions.Application;

namespace A.Square.PublicApi.IntegrationTests;

public sealed class QuarantineBlobLeaseReleaseCleanupTests
{
    [Fact]
    public async Task Stalled_release_returns_within_cleanup_budget_and_abandons_lease()
    {
        var lease = new TestBlobLease("key-a", releaseDelay: TimeSpan.FromSeconds(30));
        var started = DateTime.UtcNow;
        await QuarantineBlobLeaseAcquisition.ReleaseQuietlyAsync(
            [lease],
            TimeSpan.FromSeconds(1));
        var elapsed = DateTime.UtcNow - started;
        Assert.True(elapsed < TimeSpan.FromSeconds(5), $"Release ignored cleanup budget ({elapsed}).");
        Assert.True(lease.IsAbandonedUntilExpiry);
    }

    [Fact]
    public async Task Multi_file_release_is_bounded_by_total_budget_not_per_lease_network_timeout()
    {
        var leases = new IQuarantineBlobLease[]
        {
            new TestBlobLease("a", TimeSpan.FromSeconds(30)),
            new TestBlobLease("b", TimeSpan.FromSeconds(30)),
            new TestBlobLease("c", TimeSpan.FromSeconds(30)),
        };
        var started = DateTime.UtcNow;
        await QuarantineBlobLeaseAcquisition.ReleaseQuietlyAsync(leases, TimeSpan.FromSeconds(1));
        var elapsed = DateTime.UtcNow - started;
        Assert.True(elapsed < TimeSpan.FromSeconds(6), $"Multi-lease cleanup scaled with N ({elapsed}).");
        Assert.All(leases, lease => Assert.True(lease.IsAbandonedUntilExpiry));
    }

    [Fact]
    public async Task Partial_acquisition_releases_already_acquired_leases_within_budget()
    {
        var storage = new PartialAcquireStorage();
        var started = DateTime.UtcNow;
        await Assert.ThrowsAsync<SubmissionException>(
            () => QuarantineBlobLeaseAcquisition.AcquireSortedAsync(
                storage,
                ["aaa", "zzz"],
                CancellationToken.None,
                TimeSpan.FromSeconds(1)));
        var elapsed = DateTime.UtcNow - started;
        Assert.True(elapsed < TimeSpan.FromSeconds(5), $"Partial acquisition cleanup hung ({elapsed}).");
        Assert.True(storage.FirstLease!.IsAbandonedUntilExpiry);
        Assert.Equal(2, storage.AcquireCount);
    }

    private sealed class PartialAcquireStorage : IQuarantineBlobStorage
    {
        public bool SupportsEnumeration => false;

        public string ProviderIdentity => "partial";

        public int AcquireCount { get; private set; }

        public TestBlobLease? FirstLease { get; private set; }

        public string GenerateOpaqueStorageKey() => Guid.NewGuid().ToString("N");

        public Task<StagedBlob> StageAsync(
            Stream content,
            string contentType,
            string sha256Hex,
            string kind,
            string correlationId,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task DeleteIdempotentAsync(string storageKey, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<bool> ExistsAsync(string storageKey, CancellationToken cancellationToken) =>
            Task.FromResult(true);

        public Task<IQuarantineBlobLease> AcquireLeaseAsync(string storageKey, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            AcquireCount++;
            if (AcquireCount == 1)
            {
                FirstLease = new TestBlobLease(storageKey, TimeSpan.FromSeconds(30));
                return Task.FromResult<IQuarantineBlobLease>(FirstLease);
            }

            throw SubmissionException.DependencyUnavailable();
        }

        public Task DeleteWhileLeasedAsync(IQuarantineBlobLease lease, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<QuarantineBlobListPage> ListPageAsync(
            string? continuationToken,
            int pageSize,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }
}

[Collection(PostgreSqlCollection.Name)]
public sealed class QuarantineBlobLeaseReleasePermitPostgreSqlTests
{
    private const string CareerSlug = "wp13-lease-release-career";
    private readonly PostgreSqlFixture _fixture;

    public QuarantineBlobLeaseReleasePermitPostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Stalled_release_returns_permit_and_keeps_unreleased_lease_until_expiry()
    {
        await using var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(
            _fixture.ConnectionString,
            new SubmissionTestHostOptions
            {
                ExtraConfiguration = new Dictionary<string, string?>
                {
                    ["Submissions:RateLimiting:UploadConcurrency:PermitLimit"] = "1",
                    ["Submissions:RateLimiting:Global:PermitLimit"] = "100",
                    ["Submissions:RateLimiting:CareerApplications:PermitLimit"] = "100",
                    ["Submissions:Blob:LeaseReleaseTimeoutSeconds"] = "1",
                },
            });
        await SubmissionTestSupport.SeedOpportunityAsync(harness.Factory.Services, CareerSlug);
        harness.BlobSpy.ReleaseDelay = TimeSpan.FromSeconds(30);
        harness.BlobSpy.LeaseDuration = TimeSpan.FromSeconds(15);

        using var first = SubmissionTestSupport.CreateCareerApplicationMessage(
            CareerSlug,
            Guid.NewGuid(),
            SubmissionTestSupport.BaseCareerScalars());
        var started = DateTime.UtcNow;
        using var firstResponse = await harness.Client.SendAsync(first);
        var elapsed = DateTime.UtcNow - started;
        Assert.True(elapsed < TimeSpan.FromSeconds(8), $"Acceptance held the permit during stalled release ({elapsed}).");
        Assert.Equal(System.Net.HttpStatusCode.Created, firstResponse.StatusCode);
        var storageKey = Assert.Single(harness.BlobSpy.StagedKeys);
        Assert.True(harness.BlobSpy.HasActiveLease(storageKey));

        using var second = SubmissionTestSupport.CreateCareerApplicationMessage(
            CareerSlug,
            Guid.NewGuid(),
            SubmissionTestSupport.BaseCareerScalars());
        using var secondResponse = await harness.Client.SendAsync(second);
        Assert.Equal(System.Net.HttpStatusCode.Created, secondResponse.StatusCode);
    }
}
