using System.Net;
using A.Square.PublicApi.Modules.Submissions.Application;
using A.Square.PublicApi.Modules.Submissions.Domain;
using A.Square.PublicApi.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.PublicApi.IntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class SubmissionRealConcurrencyPostgreSqlTests
{
    private const string CareerSlug = "wp13-real-concurrency";
    private readonly PostgreSqlFixture _fixture;

    public SubmissionRealConcurrencyPostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Concurrent_identical_career_requests_arbitrate_to_one_aggregate()
    {
        await using var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(_fixture.ConnectionString);
        await SubmissionTestSupport.SeedOpportunityAsync(harness.Factory.Services, CareerSlug);
        harness.Controls.InsertSaveBarrier = new ManualResetEventSlim(false);
        harness.Controls.InsertReached = new ManualResetEventSlim(false);
        harness.Controls.InsertSaveBarrierParties = 2;
        var key = Guid.NewGuid();
        var firstTask = harness.Client.SendAsync(
            SubmissionTestSupport.CreateCareerApplicationMessage(
                CareerSlug,
                key,
                SubmissionTestSupport.BaseCareerScalars()));
        var secondTask = harness.Client.SendAsync(
            SubmissionTestSupport.CreateCareerApplicationMessage(
                CareerSlug,
                key,
                SubmissionTestSupport.BaseCareerScalars()));
        Assert.True(harness.Controls.WaitForInsertReached(TimeSpan.FromSeconds(60)));
        harness.Controls.InsertSaveBarrier.Set();
        using var firstResponse = await firstTask;
        using var secondResponse = await secondTask;

        Assert.All(
            new[] { firstResponse, secondResponse },
            response => Assert.Equal(HttpStatusCode.Created, response.StatusCode));

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        Assert.Equal(1, await db.Set<CareerApplication>().CountAsync(CancellationToken.None));
        Assert.Equal(1, await db.Set<CvFile>().CountAsync(CancellationToken.None));
        Assert.Equal(1, await db.Set<NotificationOutbox>().CountAsync(CancellationToken.None));
        Assert.Empty(await db.Set<CareerApplicationStatusHistory>().ToListAsync(CancellationToken.None));
        Assert.True(harness.BlobSpy.StageCount is 1 or 2);
        if (harness.BlobSpy.StageCount == 2)
        {
            Assert.True(harness.BlobSpy.DeleteCount >= 1);
        }
    }
}
