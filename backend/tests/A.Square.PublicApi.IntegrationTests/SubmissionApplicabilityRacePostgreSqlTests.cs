using System.Net;
using System.Text.Json;
using A.Square.PublicApi.Modules.Careers.Domain;
using A.Square.PublicApi.Modules.Departments.Domain;
using A.Square.PublicApi.Modules.Departments.Infrastructure;
using A.Square.PublicApi.Modules.Submissions.Domain;
using A.Square.PublicApi.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.PublicApi.IntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class SubmissionApplicabilityRacePostgreSqlTests
{
    private const string OpenSlug = "wp13-race-opportunity";
    private readonly PostgreSqlFixture _fixture;

    public SubmissionApplicabilityRacePostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Opportunity_closed_after_blob_staging_returns_conflict_without_row_and_compensates()
    {
        await RunCareerCloseAfterStagingRaceAsync();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public async Task Opportunity_closed_after_blob_staging_is_stable_across_consecutive_runs(int run)
    {
        _ = run;
        await RunCareerCloseAfterStagingRaceAsync();
    }

    [Fact]
    public async Task Service_department_unpublished_after_blob_staging_returns_conflict_without_row()
    {
        await RunServiceUnpublishAfterStagingRaceAsync();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public async Task Service_department_unpublished_after_blob_staging_is_stable_across_consecutive_runs(int run)
    {
        _ = run;
        await RunServiceUnpublishAfterStagingRaceAsync();
    }

    [Fact]
    public async Task Concurrent_close_after_lock_blocks_until_transaction_finishes()
    {
        await using var harness = await CreateHarnessAsync();
        var reached = new ManualResetEventSlim(false);
        var continueBarrier = new ManualResetEventSlim(false);
        harness.TestCoordination.AfterApplicabilityLockSignal = reached;
        harness.TestCoordination.AfterApplicabilityLockBarrier = continueBarrier;
        try
        {
            var sendTask = harness.Client.SendAsync(
                SubmissionTestSupport.CreateCareerApplicationMessage(
                    OpenSlug,
                    Guid.NewGuid(),
                    SubmissionTestSupport.BaseCareerScalars()));

            Assert.True(reached.Wait(TimeSpan.FromSeconds(30)));
            var closeTask = CloseOpportunityAsync(harness, OpenSlug);
            continueBarrier.Set();
            using var response = await sendTask;
            await closeTask;

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            Assert.Equal(1, await CountApplicationsAsync(harness));
        }
        finally
        {
            continueBarrier.Set();
            harness.TestCoordination.Reset();
        }
    }

    private async Task RunCareerCloseAfterStagingRaceAsync()
    {
        await using var harness = await CreateHarnessAsync();
        harness.Controls.PostBlobStageBarrier = new ManualResetEventSlim(false);
        harness.Controls.BlobStageReached = new ManualResetEventSlim(false);
        var sendTask = harness.Client.SendAsync(
            SubmissionTestSupport.CreateCareerApplicationMessage(
                OpenSlug,
                Guid.NewGuid(),
                SubmissionTestSupport.BaseCareerScalars()));

        Assert.True(harness.Controls.WaitForBlobStageReached(TimeSpan.FromSeconds(30)));
        Assert.True(harness.Trace.Count("BlobStage") >= 1);

        await CloseOpportunityAsync(harness, OpenSlug);
        Assert.Equal(
            CareerOpportunityStatuses.Closed,
            await ReadOpportunityStatusAsync(harness, OpenSlug));

        harness.Controls.PostBlobStageBarrier.Set();
        using var response = await sendTask;
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        using var document = JsonDocument.Parse(body);
        Assert.Equal("ASQ-OPPORTUNITY-CLOSED", document.RootElement.GetProperty("errorCode").GetString());
        Assert.Equal(0, await CountApplicationsAsync(harness));
        Assert.True(harness.Trace.Count("BlobDelete") >= 1 || harness.BlobSpy.DeleteCount >= 1);
    }

    private async Task RunServiceUnpublishAfterStagingRaceAsync()
    {
        await using var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(_fixture.ConnectionString);
        harness.Controls.PostBlobStageBarrier = new ManualResetEventSlim(false);
        harness.Controls.BlobStageReached = new ManualResetEventSlim(false);
        var files = new[] { ("attachments", SubmissionTestSupport.MinimalPdfBytes(), "brief.pdf", "application/pdf") };
        var sendTask = harness.Client.SendAsync(
            SubmissionTestSupport.CreateServiceRequestMessage(
                Guid.NewGuid(),
                SubmissionTestSupport.BaseServiceScalars(DepartmentSeedData.ItSolutionsSlug),
                files));

        Assert.True(harness.Controls.WaitForBlobStageReached(TimeSpan.FromSeconds(30)));
        Assert.True(harness.Trace.Count("BlobStage") >= 1);

        await UnpublishDepartmentAsync(harness, DepartmentSeedData.ItSolutionsId);
        Assert.False(await IsDepartmentPublishedAsync(harness, DepartmentSeedData.ItSolutionsId));

        harness.Controls.PostBlobStageBarrier.Set();
        using var response = await sendTask;

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(0, await CountServiceRequestsAsync(harness));
        Assert.True(harness.BlobSpy.DeleteCount >= 1 || harness.Trace.Count("BlobDelete") >= 1);
    }

    private async Task<SubmissionMigratedHarness> CreateHarnessAsync()
    {
        var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(_fixture.ConnectionString);
        await SubmissionTestSupport.SeedOpportunityAsync(harness.Factory.Services, OpenSlug);
        return harness;
    }

    private static async Task CloseOpportunityAsync(SubmissionMigratedHarness harness, string slug)
    {
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        var opportunity = await db.Set<CareerOpportunity>().SingleAsync(item => item.Slug == slug);
        opportunity.Status = CareerOpportunityStatuses.Closed;
        await db.SaveChangesAsync(CancellationToken.None);
    }

    private static async Task UnpublishDepartmentAsync(SubmissionMigratedHarness harness, Guid departmentId)
    {
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        var department = await db.Set<Department>().SingleAsync(item => item.Id == departmentId);
        department.IsPublished = false;
        await db.SaveChangesAsync(CancellationToken.None);
    }

    private static async Task<string> ReadOpportunityStatusAsync(SubmissionMigratedHarness harness, string slug)
    {
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        return await db.Set<CareerOpportunity>()
            .Where(item => item.Slug == slug)
            .Select(item => item.Status)
            .SingleAsync(CancellationToken.None);
    }

    private static async Task<bool> IsDepartmentPublishedAsync(SubmissionMigratedHarness harness, Guid departmentId)
    {
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        return await db.Set<Department>()
            .Where(item => item.Id == departmentId)
            .Select(item => item.IsPublished)
            .SingleAsync(CancellationToken.None);
    }

    private static async Task<int> CountApplicationsAsync(SubmissionMigratedHarness harness)
    {
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        return await db.Set<CareerApplication>().CountAsync(CancellationToken.None);
    }

    private static async Task<int> CountServiceRequestsAsync(SubmissionMigratedHarness harness)
    {
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        return await db.Set<ServiceRequest>().CountAsync(CancellationToken.None);
    }
}
