using System.Net;
using A.Square.PublicApi.Modules.Submissions.Application;
using A.Square.PublicApi.Modules.Submissions.Domain;
using A.Square.PublicApi.Modules.Submissions.Infrastructure;
using A.Square.PublicApi.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using System.Reflection;

namespace A.Square.PublicApi.IntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class SubmissionDeadlineCancellationPostgreSqlTests
{
    private const string CareerSlug = "wp13-deadline-cancel-career";
    private readonly PostgreSqlFixture _fixture;

    public SubmissionDeadlineCancellationPostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Exists_check_cancellation_releases_lease_and_does_not_commit()
    {
        await using var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(
            _fixture.ConnectionString,
            new SubmissionTestHostOptions
            {
                ExtraConfiguration = new Dictionary<string, string?>
                {
                    ["Submissions:Blob:ExistenceTimeoutSeconds"] = "1",
                },
            });
        await SubmissionTestSupport.SeedOpportunityAsync(harness.Factory.Services, CareerSlug);
        harness.BlobSpy.ExistsDelay = TimeSpan.FromSeconds(30);

        using var request = SubmissionTestSupport.CreateCareerApplicationMessage(
            CareerSlug,
            Guid.NewGuid(),
            SubmissionTestSupport.BaseCareerScalars());
        var started = DateTime.UtcNow;
        using var response = await harness.Client.SendAsync(request);
        var elapsed = DateTime.UtcNow - started;

        Assert.True(elapsed < TimeSpan.FromSeconds(8), $"Exists check ignored cancellation ({elapsed}).");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.All(harness.BlobSpy.StagedKeys, key => Assert.False(harness.BlobSpy.HasActiveLease(key)));

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        Assert.Equal(0, await db.Set<CareerApplication>().CountAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Recon_delete_cancellation_abandons_lease_and_returns_promptly()
    {
        await using var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(
            _fixture.ConnectionString,
            new SubmissionTestHostOptions { EnableBlobEnumeration = true });
        const string storageKey = "deadline-recon-delete";
        await harness.BlobSpy.StageKnownKeyAsync(storageKey);
        harness.BlobSpy.SetStagedAge(storageKey, DateTimeOffset.UtcNow.AddHours(-2));
        harness.BlobSpy.DeleteDelay = TimeSpan.FromSeconds(30);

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
                    DeleteTimeoutSeconds = 1,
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
                    CycleTimeoutSeconds = 2,
                },
            });

        var started = DateTime.UtcNow;
        await InvokeCycleAsync(recon);
        var elapsed = DateTime.UtcNow - started;
        Assert.True(elapsed < TimeSpan.FromSeconds(8), $"Recon delete ignored cancellation ({elapsed}).");
        Assert.True(harness.BlobSpy.HasActiveLease(storageKey));
    }

    [Fact]
    public void Spool_cleanup_observes_a_cancelled_cycle_and_leaves_the_ledger_intact()
    {
        using var harness = TempSpoolBoundedReconciliationTests.SpoolLedgerHarness.Create("deadline");
        var directory = harness.CreateAbandoned(fileCount: 5, TimeSpan.FromHours(3));

        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var started = DateTime.UtcNow;
        var result = harness.Reconcile(cts.Token);
        var elapsed = DateTime.UtcNow - started;

        Assert.True(elapsed < TimeSpan.FromSeconds(2), $"Spool cleanup ignored cancellation ({elapsed}).");
        Assert.Equal(0, result.Deleted);
        Assert.Equal(0, result.EntriesDeleted);
        Assert.True(Directory.Exists(directory));
        var integrity = harness.Ledger.ValidateIntegrity(CancellationToken.None);
        Assert.Equal(1, integrity.TrackedSpools);
        Assert.Equal(5, integrity.TrackedFiles);
    }

    [Fact]
    public void Spool_cleanup_stops_between_spools_when_the_cycle_deadline_elapses()
    {
        using var harness = TempSpoolBoundedReconciliationTests.SpoolLedgerHarness.Create("mid-cycle");
        var directories = new List<string>();
        for (var i = 0; i < 12; i++)
        {
            directories.Add(harness.CreateAbandoned(fileCount: 5, TimeSpan.FromHours(3)));
        }

        using var cts = new CancellationTokenSource();
        cts.CancelAfter(TimeSpan.FromMilliseconds(5));
        var started = DateTime.UtcNow;
        var result = harness.Reconcile(cts.Token);
        var elapsed = DateTime.UtcNow - started;

        Assert.True(elapsed < TimeSpan.FromSeconds(5), $"Spool cleanup ignored the cycle deadline ({elapsed}).");
        Assert.True(result.Deleted < directories.Count);
        Assert.Contains(directories, Directory.Exists);
    }

    private static async Task InvokeCycleAsync(QuarantineBlobReconciliationHostedService service)
    {
        var method = typeof(QuarantineBlobReconciliationHostedService).GetMethod(
            "RunCycleAsync",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(method);
        await (Task)method.Invoke(service, [CancellationToken.None])!;
    }
}
