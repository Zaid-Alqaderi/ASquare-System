using System.Net;
using System.Reflection;
using A.Square.PublicApi.Modules.Careers.Domain;
using A.Square.PublicApi.Modules.Departments.Infrastructure;
using A.Square.PublicApi.Modules.Submissions.Application;
using A.Square.PublicApi.Modules.Submissions.Domain;
using A.Square.PublicApi.Modules.Submissions.Infrastructure;
using A.Square.PublicApi.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace A.Square.PublicApi.IntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class QuarantineBlobLeaseCoordinationPostgreSqlTests
{
    private const string CareerSlug = "wp13-lease-coord-career";
    private readonly PostgreSqlFixture _fixture;

    public QuarantineBlobLeaseCoordinationPostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Acceptance_holds_lease_and_advisory_lock_then_recon_retains_committed_reference()
    {
        await using var harness = await CreateHarnessAsync();
        await SubmissionTestSupport.SeedOpportunityAsync(harness.Factory.Services, CareerSlug);

        var leaseAcquired = new ManualResetEventSlim(false);
        var leaseContinue = new ManualResetEventSlim(false);
        harness.TestCoordination.BlobLeaseAcquiredSignal = leaseAcquired;
        harness.TestCoordination.BlobLeaseContinueBarrier = leaseContinue;
        try
        {
            using var request = SubmissionTestSupport.CreateCareerApplicationMessage(
                CareerSlug,
                Guid.NewGuid(),
                SubmissionTestSupport.BaseCareerScalars());
            var post = harness.Client.SendAsync(request);
            Assert.True(leaseAcquired.Wait(TimeSpan.FromSeconds(30)));
            var storageKey = Assert.Single(harness.BlobSpy.StagedKeys);
            harness.BlobSpy.SetStagedAge(storageKey, DateTimeOffset.UtcNow.AddHours(-2));
            Assert.True(harness.BlobSpy.HasActiveLease(storageKey));

            var reconAtLock = new ManualResetEventSlim(false);
            var reconGotLock = new ManualResetEventSlim(false);
            harness.TestCoordination.BeforeAdvisoryLockSignal = reconAtLock;
            harness.TestCoordination.AdvisoryLockAcquiredSignal = reconGotLock;
            var recon = CreateRecon(harness);
            var reconTask = InvokeCycleAsync(recon);
            Assert.True(reconAtLock.Wait(TimeSpan.FromSeconds(30)));
            Assert.False(reconGotLock.IsSet);
            Assert.Contains(storageKey, harness.BlobSpy.StagedKeys);

            leaseContinue.Set();
            using var response = await post;
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            await reconTask;

            await InvokeCycleAsync(CreateRecon(harness));
            Assert.Contains(storageKey, harness.BlobSpy.StagedKeys);

            await using var scope = harness.Factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
            Assert.Equal(1, await db.Set<CareerApplication>().CountAsync(CancellationToken.None));
            Assert.Equal(storageKey, (await db.Set<CvFile>().SingleAsync(CancellationToken.None)).StorageKey);
        }
        finally
        {
            harness.TestCoordination.Reset();
        }
    }

    [Fact]
    public async Task Recon_holds_lease_then_deletes_and_later_acceptance_fails_because_blob_is_absent()
    {
        await using var harness = await CreateHarnessAsync();
        await SubmissionTestSupport.SeedOpportunityAsync(harness.Factory.Services, CareerSlug);
        harness.Controls.PostBlobStageBarrier = new ManualResetEventSlim(false);
        harness.Controls.BlobStageReached = new ManualResetEventSlim(false);

        using var request = SubmissionTestSupport.CreateCareerApplicationMessage(
            CareerSlug,
            Guid.NewGuid(),
            SubmissionTestSupport.BaseCareerScalars());
        var post = harness.Client.SendAsync(request);
        Assert.True(harness.Controls.WaitForBlobStageReached(TimeSpan.FromSeconds(30)));
        var storageKey = Assert.Single(harness.BlobSpy.StagedKeys);
        harness.BlobSpy.SetStagedAge(storageKey, DateTimeOffset.UtcNow.AddHours(-2));

        await InvokeCycleAsync(CreateRecon(harness));
        Assert.DoesNotContain(storageKey, harness.BlobSpy.StagedKeys);
        Assert.False(await harness.BlobSpy.ExistsAsync(storageKey, CancellationToken.None));

        harness.Controls.PostBlobStageBarrier.Set();
        using var response = await post;
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.False(harness.BlobSpy.HasActiveLease(storageKey));

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        Assert.Equal(0, await db.Set<CareerApplication>().CountAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Multi_file_service_request_acquires_leases_in_storage_key_order()
    {
        await using var harness = await CreateHarnessAsync();
        using var request = SubmissionTestSupport.CreateServiceRequestMessage(
            Guid.NewGuid(),
            SubmissionTestSupport.BaseServiceScalars(DepartmentSeedData.ItSolutionsSlug),
            [
                ("attachments", SubmissionTestSupport.MinimalPdfBytes(), "a.pdf", "application/pdf"),
                ("attachments", SubmissionTestSupport.MinimalPdfBytes(), "b.pdf", "application/pdf"),
                ("attachments", SubmissionTestSupport.MinimalPdfBytes(), "c.pdf", "application/pdf"),
            ]);

        using var response = await harness.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var staged = harness.BlobSpy.StageEvidence.Select(item => item.StorageKey).ToArray();
        Assert.Equal(3, staged.Length);
        var expected = staged.OrderBy(key => key, StringComparer.Ordinal).ToArray();
        Assert.Equal(expected, harness.BlobSpy.AcquiredLeaseOrder);
    }

    [Fact]
    public async Task Missing_blob_after_lease_prevents_acceptance_commit()
    {
        await using var harness = await CreateHarnessAsync();
        await SubmissionTestSupport.SeedOpportunityAsync(harness.Factory.Services, CareerSlug);

        var existsStarted = new ManualResetEventSlim(false);
        var existsContinue = new ManualResetEventSlim(false);
        harness.TestCoordination.ExistsCheckStarted = existsStarted;
        harness.TestCoordination.ExistsCheckContinueBarrier = existsContinue;
        try
        {
            using var request = SubmissionTestSupport.CreateCareerApplicationMessage(
                CareerSlug,
                Guid.NewGuid(),
                SubmissionTestSupport.BaseCareerScalars());
            var post = harness.Client.SendAsync(request);
            Assert.True(existsStarted.Wait(TimeSpan.FromSeconds(30)));
            var storageKey = Assert.Single(harness.BlobSpy.StagedKeys);
            Assert.True(harness.BlobSpy.HasActiveLease(storageKey));
            harness.BlobSpy.RemoveBlobIgnoringLease(storageKey);
            existsContinue.Set();

            using var response = await post;
            Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
            Assert.False(harness.BlobSpy.HasActiveLease(storageKey));

            await using var scope = harness.Factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
            Assert.Equal(0, await db.Set<CareerApplication>().CountAsync(CancellationToken.None));
        }
        finally
        {
            harness.TestCoordination.Reset();
        }
    }

    [Fact]
    public async Task Lease_conflict_blocks_recon_delete_while_acceptance_holds_lease()
    {
        await using var harness = await CreateHarnessAsync();
        const string storageKey = "lease-conflict-key";
        await harness.BlobSpy.StageKnownKeyAsync(storageKey);
        harness.BlobSpy.SetStagedAge(storageKey, DateTimeOffset.UtcNow.AddHours(-2));
        await using var held = await harness.BlobSpy.AcquireLeaseAsync(storageKey, CancellationToken.None);
        Assert.True(harness.BlobSpy.HasActiveLease(storageKey));

        await InvokeCycleAsync(CreateRecon(harness));
        Assert.Contains(storageKey, harness.BlobSpy.StagedKeys);

        await held.ReleaseAsync(CancellationToken.None);
        await InvokeCycleAsync(CreateRecon(harness));
        Assert.DoesNotContain(storageKey, harness.BlobSpy.StagedKeys);
    }

    [Fact]
    public async Task Lease_expiry_does_not_leave_a_permanent_lock()
    {
        await using var harness = await CreateHarnessAsync();
        var time = new MutableTimeProvider(DateTimeOffset.UtcNow);
        harness.BlobSpy.Time = time;
        harness.BlobSpy.LeaseDuration = TimeSpan.FromSeconds(15);
        const string storageKey = "lease-expiry-key";
        await harness.BlobSpy.StageKnownKeyAsync(storageKey);
        harness.BlobSpy.SetStagedAge(storageKey, time.GetUtcNow().AddHours(-2));

        var lease = await harness.BlobSpy.AcquireLeaseAsync(storageKey, CancellationToken.None);
        lease.AbandonUntilExpiry();
        Assert.True(lease.IsAbandonedUntilExpiry);
        Assert.True(harness.BlobSpy.HasActiveLease(storageKey));

        await Assert.ThrowsAsync<SubmissionException>(
            () => harness.BlobSpy.AcquireLeaseAsync(storageKey, CancellationToken.None));

        time.Advance(TimeSpan.FromSeconds(16));
        harness.BlobSpy.ExpireLeases();
        Assert.False(harness.BlobSpy.HasActiveLease(storageKey));

        await using var replacement = await harness.BlobSpy.AcquireLeaseAsync(storageKey, CancellationToken.None);
        Assert.True(harness.BlobSpy.HasActiveLease(storageKey));
        await replacement.ReleaseAsync(CancellationToken.None);
    }

    [Fact]
    public async Task Late_delete_timeout_abandons_lease_and_never_persists_a_reference()
    {
        await using var harness = await CreateHarnessAsync();
        await SubmissionTestSupport.SeedOpportunityAsync(harness.Factory.Services, CareerSlug);
        harness.BlobSpy.DeleteDelay = TimeSpan.FromSeconds(30);
        harness.BlobSpy.DelayedDeleteCompletion = TimeSpan.FromMilliseconds(200);
        harness.Controls.PostBlobStageBarrier = new ManualResetEventSlim(false);
        harness.Controls.BlobStageReached = new ManualResetEventSlim(false);

        var reconLease = new ManualResetEventSlim(false);
        harness.TestCoordination.BlobLeaseAcquiredSignal = reconLease;
        try
        {
            using var request = SubmissionTestSupport.CreateCareerApplicationMessage(
                CareerSlug,
                Guid.NewGuid(),
                SubmissionTestSupport.BaseCareerScalars());
            var post = harness.Client.SendAsync(request);
            Assert.True(harness.Controls.WaitForBlobStageReached(TimeSpan.FromSeconds(30)));
            var storageKey = Assert.Single(harness.BlobSpy.StagedKeys);
            harness.BlobSpy.SetStagedAge(storageKey, DateTimeOffset.UtcNow.AddHours(-2));

            var reconTask = InvokeCycleAsync(CreateRecon(harness, cycleTimeoutSeconds: 5, deleteTimeoutSeconds: 1));
            Assert.True(reconLease.Wait(TimeSpan.FromSeconds(30)));
            Assert.True(harness.BlobSpy.HasActiveLease(storageKey));

            harness.Controls.PostBlobStageBarrier.Set();
            using var response = await post;
            Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);

            try
            {
                await reconTask;
            }
            catch (OperationCanceledException)
            {
            }

            Assert.True(harness.BlobSpy.HasActiveLease(storageKey));

            await Task.Delay(TimeSpan.FromMilliseconds(400));
            Assert.False(await harness.BlobSpy.ExistsAsync(storageKey, CancellationToken.None));

            await using var scope = harness.Factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
            Assert.Equal(0, await db.Set<CareerApplication>().CountAsync(CancellationToken.None));
            Assert.Equal(0, await db.Set<CvFile>().CountAsync(CancellationToken.None));
        }
        finally
        {
            harness.TestCoordination.Reset();
        }
    }

    private Task<SubmissionMigratedHarness> CreateHarnessAsync() =>
        SubmissionTestSupport.CreateEnabledHarnessAsync(
            _fixture.ConnectionString,
            new SubmissionTestHostOptions
            {
                EnableBlobEnumeration = true,
                ExtraConfiguration = new Dictionary<string, string?>
                {
                    ["Submissions:Reconciliation:QuarantineIntervalSeconds"] = "86400",
                    ["Submissions:Reconciliation:MinimumOrphanAgeSeconds"] = "900",
                },
            });

    private static QuarantineBlobReconciliationHostedService CreateRecon(
        SubmissionMigratedHarness harness,
        int cycleTimeoutSeconds = 30,
        int deleteTimeoutSeconds = 15) =>
        CleanupSupervisorTestRegistration.CreateReconciliationService(
            harness.BlobSpy,
            harness.Factory.Services,
            new SubmissionsOptions
            {
                Blob =
                {
                    ServiceUri = "https://example.blob.core.windows.net",
                    ContainerName = AzureQuarantineBlobStorage.ContainerName,
                    UseDevelopmentEmulator = true,
                    DeleteTimeoutSeconds = deleteTimeoutSeconds,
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
                    QuarantineBatchSize = 100,
                    MaxCandidatesPerCycle = 100,
                    MaxPagesPerCycle = 10,
                    CycleTimeoutSeconds = cycleTimeoutSeconds,
                },
            });

    private static async Task InvokeCycleAsync(QuarantineBlobReconciliationHostedService service)
    {
        var method = typeof(QuarantineBlobReconciliationHostedService).GetMethod(
            "RunCycleAsync",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(method);
        await (Task)method.Invoke(service, [CancellationToken.None])!;
    }
}
