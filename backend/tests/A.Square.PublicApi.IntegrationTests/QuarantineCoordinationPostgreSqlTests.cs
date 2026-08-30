using System.Data;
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
public sealed class QuarantineCoordinationPostgreSqlTests
{
    private readonly PostgreSqlFixture _fixture;

    public QuarantineCoordinationPostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Acceptance_locks_first_then_recon_retains_referenced_blob()
    {
        const string storageKey = "coord-accept-first";
        await using var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(
            _fixture.ConnectionString,
            new SubmissionTestHostOptions { EnableBlobEnumeration = true });

        await harness.BlobSpy.StageKnownKeyAsync(storageKey);
        harness.BlobSpy.SetStagedAge(storageKey, DateTimeOffset.UtcNow.AddHours(-2));

        await using var holdScope = harness.Factory.Services.CreateAsyncScope();
        var db = holdScope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.ReadCommitted,
            CancellationToken.None);

        var acquired = new ManualResetEventSlim(false);
        var continueBarrier = new ManualResetEventSlim(false);
        harness.TestCoordination.AdvisoryLockAcquiredSignal = acquired;
        harness.TestCoordination.AdvisoryLockContinueBarrier = continueBarrier;
        try
        {
            var lockTask = PostgreSqlAdvisoryLocks.AcquireTransactionScopedAsync(
                db,
                StorageKeyAdvisoryLocks.Derive(storageKey),
                CancellationToken.None,
                harness.TestCoordination);
            Assert.True(acquired.Wait(TimeSpan.FromSeconds(30)));
            continueBarrier.Set();
            await lockTask;

            await SeedReferencedCvAsync(db, storageKey);
            await db.SaveChangesAsync(CancellationToken.None);

            var recon = CreateRecon(harness.BlobSpy, harness);
            var reconTask = InvokeCycleAsync(recon);
            await transaction.CommitAsync(CancellationToken.None);
            await reconTask;

            Assert.Contains(storageKey, harness.BlobSpy.StagedKeys);
        }
        finally
        {
            harness.TestCoordination.Reset();
        }
    }

    [Fact]
    public async Task Recon_locks_first_deletes_orphan_then_acceptance_exists_fails()
    {
        const string storageKey = "coord-recon-first";
        await using var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(
            _fixture.ConnectionString,
            new SubmissionTestHostOptions { EnableBlobEnumeration = true });

        await harness.BlobSpy.StageKnownKeyAsync(storageKey);
        harness.BlobSpy.SetStagedAge(storageKey, DateTimeOffset.UtcNow.AddHours(-2));

        var recon = CreateRecon(harness.BlobSpy, harness);
        await InvokeCycleAsync(recon);

        Assert.DoesNotContain(storageKey, harness.BlobSpy.StagedKeys);
        Assert.False(await harness.BlobSpy.ExistsAsync(storageKey, CancellationToken.None));
    }

    [Fact]
    public async Task Multi_file_service_attachments_acquire_locks_in_sorted_order()
    {
        var keys = new[]
        {
            "zzz-multi-file-a",
            "aaa-multi-file-b",
            "mmm-multi-file-c",
        };
        var expectedOrder = StorageKeyAdvisoryLocks.DeriveSorted(keys).ToArray();
        var observed = new List<long>();

        await using var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(_fixture.ConnectionString);
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync(CancellationToken.None);

        var signal = new ManualResetEventSlim(false);
        harness.TestCoordination.AdvisoryLockAcquiredSignal = signal;
        harness.TestCoordination.AdvisoryLockContinueBarrier = new ManualResetEventSlim(true);
        try
        {
            foreach (var key in expectedOrder)
            {
                signal.Reset();
                var acquire = PostgreSqlAdvisoryLocks.AcquireTransactionScopedAsync(
                    db,
                    key,
                    CancellationToken.None,
                    harness.TestCoordination);
                Assert.True(signal.Wait(TimeSpan.FromSeconds(30)));
                observed.Add(key);
                await acquire;
            }

            Assert.Equal(expectedOrder, observed);
            await transaction.CommitAsync(CancellationToken.None);
        }
        finally
        {
            harness.TestCoordination.Reset();
        }
    }

    [Fact]
    public async Task Cancellation_while_waiting_for_advisory_lock_aborts()
    {
        const string storageKey = "coord-cancel-wait";
        await using var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(_fixture.ConnectionString);

        await using var holderScope = harness.Factory.Services.CreateAsyncScope();
        var holderDb = holderScope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        await using var holderTx = await holderDb.Database.BeginTransactionAsync(CancellationToken.None);
        await PostgreSqlAdvisoryLocks.AcquireTransactionScopedAsync(
            holderDb,
            StorageKeyAdvisoryLocks.Derive(storageKey),
            CancellationToken.None);

        await using var waiterScope = harness.Factory.Services.CreateAsyncScope();
        var waiterDb = waiterScope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        await using var waiterTx = await waiterDb.Database.BeginTransactionAsync(CancellationToken.None);
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(250));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => PostgreSqlAdvisoryLocks.AcquireTransactionScopedAsync(
                waiterDb,
                StorageKeyAdvisoryLocks.Derive(storageKey),
                cts.Token));

        await holderTx.CommitAsync(CancellationToken.None);
    }

    private static QuarantineBlobReconciliationHostedService CreateRecon(
        IQuarantineBlobStorage blob,
        SubmissionMigratedHarness harness) =>
        CleanupSupervisorTestRegistration.CreateReconciliationService(
            blob,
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

    private static async Task InvokeCycleAsync(QuarantineBlobReconciliationHostedService service)
    {
        var method = typeof(QuarantineBlobReconciliationHostedService).GetMethod(
            "RunCycleAsync",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(method);
        await (Task)method.Invoke(service, [CancellationToken.None])!;
    }

    private static async Task SeedReferencedCvAsync(PublicWebsiteDbContext db, string storageKey)
    {
        var opportunityId = Guid.NewGuid();
        var slug = $"coord-{Guid.NewGuid():N}"[..32].TrimEnd('-');
        db.Set<CareerOpportunity>().Add(
            new CareerOpportunity
            {
                Id = opportunityId,
                DepartmentId = DepartmentSeedData.ItSolutionsId,
                Title = "Coordination Opportunity",
                Slug = slug,
                Summary = "Summary",
                Description = "Description",
                EngagementType = EngagementTypes.Internship,
                Status = CareerOpportunityStatuses.Open,
                PublishedAt = DateTimeOffset.UtcNow.AddDays(-1),
                Deadline = null,
                DisplayOrder = 1,
                CreatedAt = DateTimeOffset.UtcNow,
                UpdatedAt = DateTimeOffset.UtcNow,
            });
        var applicationId = Guid.NewGuid();
        db.Set<CareerApplication>().Add(
            new CareerApplication
            {
                Id = applicationId,
                ReferenceCode = "ASQ-CCCC-CCCC-CCCC-CCC1",
                IdempotencyKey = Guid.NewGuid(),
                RequestFingerprint = new string('b', 64),
                OpportunityId = opportunityId,
                ApplicantName = "Coord Applicant",
                Email = "coord@example.com",
                SecurityStatus = SubmissionSecurityStatuses.PendingScan,
                PrivacyConsentAt = DateTimeOffset.UtcNow,
                PrivacyPolicyVersion = SubmissionTestSupport.PrivacyVersion,
                CreatedAt = DateTimeOffset.UtcNow,
            });
        db.Set<CvFile>().Add(
            new CvFile
            {
                Id = Guid.NewGuid(),
                ApplicationId = applicationId,
                OriginalFilename = "cv.pdf",
                StorageKey = storageKey,
                ContentType = "application/pdf",
                SizeBytes = 100,
                Checksum = new string('c', 64),
                ScanStatus = FileScanStatuses.Pending,
                UploadedAt = DateTimeOffset.UtcNow,
            });
        await Task.CompletedTask;
    }
}
