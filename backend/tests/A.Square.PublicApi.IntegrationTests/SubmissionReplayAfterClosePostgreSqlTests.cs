using System.Net;
using System.Text.Json;
using A.Square.PublicApi.Modules.Careers.Domain;
using A.Square.PublicApi.Modules.Departments.Domain;
using A.Square.PublicApi.Modules.Departments.Infrastructure;
using A.Square.PublicApi.Modules.Submissions.Application;
using A.Square.PublicApi.Modules.Submissions.Domain;
using A.Square.PublicApi.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.PublicApi.IntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class SubmissionReplayAfterClosePostgreSqlTests
{
    private const string CareerSlug = "wp13-replay-career";
    private readonly PostgreSqlFixture _fixture;

    public SubmissionReplayAfterClosePostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Known_career_key_replays_after_opportunity_closed()
    {
        await using var harness = await CreateCareerHarnessAsync();
        var key = Guid.NewGuid();
        using (var first = SubmissionTestSupport.CreateCareerApplicationMessage(
                   CareerSlug,
                   key,
                   SubmissionTestSupport.BaseCareerScalars()))
        using (var firstResponse = await harness.Client.SendAsync(first))
        {
            Assert.Equal(HttpStatusCode.Created, firstResponse.StatusCode);
        }

        await CloseOpportunityAsync(harness, CareerSlug);
        using var replay = SubmissionTestSupport.CreateCareerApplicationMessage(
            CareerSlug,
            key,
            SubmissionTestSupport.BaseCareerScalars());
        using var replayResponse = await harness.Client.SendAsync(replay);
        Assert.Equal(HttpStatusCode.Created, replayResponse.StatusCode);
        Assert.Equal(1, await CountApplicationsAsync(harness));
        Assert.Equal(1, harness.BlobSpy.StageCount);
    }

    [Fact]
    public async Task Unknown_career_key_rejects_after_opportunity_closed()
    {
        await using var harness = await CreateCareerHarnessAsync();
        await CloseOpportunityAsync(harness, CareerSlug);
        using var request = SubmissionTestSupport.CreateCareerApplicationMessage(
            CareerSlug,
            Guid.NewGuid(),
            SubmissionTestSupport.BaseCareerScalars());
        using var response = await harness.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(0, await CountApplicationsAsync(harness));
    }

    [Fact]
    public async Task Known_career_key_fingerprint_mismatch_after_close_is_conflict()
    {
        await using var harness = await CreateCareerHarnessAsync();
        var key = Guid.NewGuid();
        using (var first = SubmissionTestSupport.CreateCareerApplicationMessage(
                   CareerSlug,
                   key,
                   SubmissionTestSupport.BaseCareerScalars()))
        using (var firstResponse = await harness.Client.SendAsync(first))
        {
            Assert.Equal(HttpStatusCode.Created, firstResponse.StatusCode);
        }

        await CloseOpportunityAsync(harness, CareerSlug);
        var other = SubmissionTestSupport.BaseCareerScalars();
        other[SubmissionFieldNames.FullName] = "Different Applicant";
        using var second = SubmissionTestSupport.CreateCareerApplicationMessage(CareerSlug, key, other);
        using var secondResponse = await harness.Client.SendAsync(second);
        var body = await secondResponse.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.Conflict, secondResponse.StatusCode);
        using var document = JsonDocument.Parse(body);
        Assert.Equal("ASQ-IDEMPOTENCY-CONFLICT", document.RootElement.GetProperty("errorCode").GetString());
        Assert.Equal(1, await CountApplicationsAsync(harness));
    }

    [Fact]
    public async Task Known_service_key_replays_after_department_unpublished()
    {
        await using var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(_fixture.ConnectionString);
        var key = Guid.NewGuid();
        using (var first = SubmissionTestSupport.CreateServiceRequestMessage(
                   key,
                   SubmissionTestSupport.BaseServiceScalars(DepartmentSeedData.ItSolutionsSlug)))
        using (var firstResponse = await harness.Client.SendAsync(first))
        {
            Assert.Equal(HttpStatusCode.Created, firstResponse.StatusCode);
        }

        await UnpublishDepartmentAsync(harness, DepartmentSeedData.ItSolutionsId);
        using var replay = SubmissionTestSupport.CreateServiceRequestMessage(
            key,
            SubmissionTestSupport.BaseServiceScalars(DepartmentSeedData.ItSolutionsSlug));
        using var replayResponse = await harness.Client.SendAsync(replay);
        Assert.Equal(HttpStatusCode.Created, replayResponse.StatusCode);
        Assert.Equal(1, await CountServiceRequestsAsync(harness));
    }

    [Fact]
    public async Task Unknown_service_key_rejects_after_department_unpublished()
    {
        await using var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(_fixture.ConnectionString);
        await UnpublishDepartmentAsync(harness, DepartmentSeedData.ItSolutionsId);
        using var request = SubmissionTestSupport.CreateServiceRequestMessage(
            Guid.NewGuid(),
            SubmissionTestSupport.BaseServiceScalars(DepartmentSeedData.ItSolutionsSlug));
        using var response = await harness.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(0, await CountServiceRequestsAsync(harness));
    }

    private async Task<SubmissionMigratedHarness> CreateCareerHarnessAsync()
    {
        var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(_fixture.ConnectionString);
        await SubmissionTestSupport.SeedOpportunityAsync(harness.Factory.Services, CareerSlug);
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
