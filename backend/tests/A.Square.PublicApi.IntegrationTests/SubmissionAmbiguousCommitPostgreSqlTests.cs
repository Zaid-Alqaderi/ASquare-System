using System.Net;
using System.Reflection;
using System.Text.Json;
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
public sealed class SubmissionAmbiguousCommitPostgreSqlTests
{
    private const string OpenSlug = "wp13-ambiguous-opportunity";
    private readonly PostgreSqlFixture _fixture;

    public SubmissionAmbiguousCommitPostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Commit_success_then_connection_failure_replays_on_retry()
    {
        await using var harness = await CreateHarnessAsync();
        harness.Controls.ThrowAfterCommit = true;
        var key = Guid.NewGuid();
        using var failed = SubmissionTestSupport.CreateCareerApplicationMessage(
            OpenSlug,
            key,
            SubmissionTestSupport.BaseCareerScalars());
        using var failedResponse = await harness.Client.SendAsync(failed);
        Assert.True(
            failedResponse.StatusCode is HttpStatusCode.ServiceUnavailable or HttpStatusCode.Created);
        Assert.Equal(1, await CountApplicationsAsync(harness));

        harness.Controls.ThrowAfterCommit = false;
        using var replay = SubmissionTestSupport.CreateCareerApplicationMessage(
            OpenSlug,
            key,
            SubmissionTestSupport.BaseCareerScalars());
        using var replayResponse = await harness.Client.SendAsync(replay);
        var body = await replayResponse.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.Created, replayResponse.StatusCode);
        Assert.Equal(1, await CountApplicationsAsync(harness));
        using var document = JsonDocument.Parse(body);
        Assert.False(string.IsNullOrWhiteSpace(document.RootElement.GetProperty("referenceCode").GetString()));
    }

    [Fact]
    public async Task Commit_success_then_request_cancellation_replays_on_retry()
    {
        await using var harness = await CreateHarnessAsync();
        harness.Controls.ThrowAfterCommitAsCancellation = true;
        var key = Guid.NewGuid();
        using var request = SubmissionTestSupport.CreateCareerApplicationMessage(
            OpenSlug,
            key,
            SubmissionTestSupport.BaseCareerScalars());
        try
        {
            using var response = await harness.Client.SendAsync(request);
            Assert.True(
                response.StatusCode is HttpStatusCode.ServiceUnavailable
                    or HttpStatusCode.Created
                    or (HttpStatusCode)499);
        }
        catch (OperationCanceledException)
        {
        }

        Assert.Equal(1, await CountApplicationsAsync(harness));

        harness.Controls.ThrowAfterCommitAsCancellation = false;
        using var replay = SubmissionTestSupport.CreateCareerApplicationMessage(
            OpenSlug,
            key,
            SubmissionTestSupport.BaseCareerScalars());
        using var replayResponse = await harness.Client.SendAsync(replay);
        Assert.Equal(HttpStatusCode.Created, replayResponse.StatusCode);
    }

    [Fact]
    public async Task Cancellation_after_staging_before_commit_compensates_when_absent()
    {
        await using var harness = await CreateHarnessAsync();
        harness.Controls.PostBlobStageBarrier = new ManualResetEventSlim(false);
        harness.Controls.BlobStageReached = new ManualResetEventSlim(false);
        var key = Guid.NewGuid();
        using var request = SubmissionTestSupport.CreateCareerApplicationMessage(
            OpenSlug,
            key,
            SubmissionTestSupport.BaseCareerScalars());
        using var cts = new CancellationTokenSource();
        var send = harness.Client.SendAsync(request, cts.Token);
        Assert.True(harness.Controls.WaitForBlobStageReached(TimeSpan.FromSeconds(30)));

        cts.Cancel();
        harness.Controls.PostBlobStageBarrier.Set();
        try
        {
            using var response = await send;
            Assert.True(
                response.StatusCode is HttpStatusCode.ServiceUnavailable
                    or (HttpStatusCode)499);
        }
        catch (OperationCanceledException)
        {
        }

        Assert.Equal(0, await CountApplicationsAsync(harness));
        Assert.True(harness.Trace.Count("BlobDelete") >= 1 || harness.BlobSpy.DeleteCount >= 1);
    }

    [Fact]
    public async Task Cancellation_during_compensation_delete_returns_dependency_unavailable()
    {
        await using var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(
            _fixture.ConnectionString,
            new SubmissionTestHostOptions { FailNextInsert = true });
        await SubmissionTestSupport.SeedOpportunityAsync(harness.Factory.Services, OpenSlug);
        harness.Controls.BlobDeleteDelay = TimeSpan.FromSeconds(2);
        using var request = SubmissionTestSupport.CreateCareerApplicationMessage(
            OpenSlug,
            Guid.NewGuid(),
            SubmissionTestSupport.BaseCareerScalars());
        using var response = await harness.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [Fact]
    public async Task Outcome_resolution_lookup_failure_returns_dependency_unavailable()
    {
        await using var harness = await CreateHarnessAsync();
        harness.Controls.ThrowAfterCommit = true;
        harness.Controls.FailIdempotencyResolution = true;
        harness.Controls.FailIdempotencyFindOnlyAfterInsert = true;
        var key = Guid.NewGuid();
        using var request = SubmissionTestSupport.CreateCareerApplicationMessage(
            OpenSlug,
            key,
            SubmissionTestSupport.BaseCareerScalars());
        using var response = await harness.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal(1, await CountApplicationsAsync(harness));
        Assert.Equal(0, harness.BlobSpy.DeleteCount);
    }

    [Fact]
    public async Task Committed_row_retains_referenced_blob_after_ambiguous_failure()
    {
        await using var harness = await CreateHarnessAsync();
        harness.Controls.ThrowAfterCommit = true;
        var key = Guid.NewGuid();
        using var request = SubmissionTestSupport.CreateCareerApplicationMessage(
            OpenSlug,
            key,
            SubmissionTestSupport.BaseCareerScalars());
        using var response = await harness.Client.SendAsync(request);
        Assert.True(
            response.StatusCode is HttpStatusCode.Created or HttpStatusCode.ServiceUnavailable);

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        var cv = await db.Set<CvFile>().SingleAsync(CancellationToken.None);
        Assert.Contains(cv.StorageKey, harness.BlobSpy.StagedKeys);
        Assert.Equal(0, harness.BlobSpy.DeleteCount);
    }

    [Fact]
    public async Task Uncommitted_orphan_is_removed_by_reconciliation()
    {
        await using var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(
            _fixture.ConnectionString,
            new SubmissionTestHostOptions
            {
                FailNextInsert = true,
                FailBlobDelete = true,
                EnableBlobEnumeration = true,
            });
        await SubmissionTestSupport.SeedOpportunityAsync(harness.Factory.Services, OpenSlug);
        using var request = SubmissionTestSupport.CreateCareerApplicationMessage(
            OpenSlug,
            Guid.NewGuid(),
            SubmissionTestSupport.BaseCareerScalars());
        using var response = await harness.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.NotEmpty(harness.BlobSpy.StagedKeys);
        var orphanKey = harness.BlobSpy.StagedKeys[0];
        harness.BlobSpy.SetStagedAge(orphanKey, DateTimeOffset.UtcNow.AddHours(-2));
        harness.BlobSpy.FailDelete = false;

        var recon = CleanupSupervisorTestRegistration.CreateReconciliationService(
            harness.BlobSpy,
            harness.Factory.Services,
            new SubmissionsOptions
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
                    QuarantineBatchSize = 100,
                    MaxCandidatesPerCycle = 100,
                    MaxPagesPerCycle = 10,
                },
            });
        await InvokeReconCycleAsync(recon);

        Assert.DoesNotContain(orphanKey, harness.BlobSpy.StagedKeys);
    }

    private async Task<SubmissionMigratedHarness> CreateHarnessAsync()
    {
        var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(_fixture.ConnectionString);
        await SubmissionTestSupport.SeedOpportunityAsync(harness.Factory.Services, OpenSlug);
        return harness;
    }

    private static async Task<int> CountApplicationsAsync(SubmissionMigratedHarness harness)
    {
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        return await db.Set<CareerApplication>().CountAsync(CancellationToken.None);
    }

    private static async Task InvokeReconCycleAsync(QuarantineBlobReconciliationHostedService service)
    {
        var method = typeof(QuarantineBlobReconciliationHostedService).GetMethod(
            "RunCycleAsync",
            BindingFlags.Instance | BindingFlags.NonPublic);
        await (Task)method!.Invoke(service, [CancellationToken.None])!;
    }
}
