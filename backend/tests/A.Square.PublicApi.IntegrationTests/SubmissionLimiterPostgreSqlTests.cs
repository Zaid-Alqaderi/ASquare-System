using System.Net;
using A.Square.PublicApi.Modules.Departments.Infrastructure;
using A.Square.PublicApi.Modules.Submissions.Application;
using A.Square.PublicApi.Modules.Submissions.Domain;
using A.Square.PublicApi.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.PublicApi.IntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class SubmissionLimiterPostgreSqlTests
{
    private const string CareerSlug = "wp13-limiter-career";
    private readonly PostgreSqlFixture _fixture;

    public SubmissionLimiterPostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Career_exhaustion_does_not_consume_service_permits()
    {
        await using var harness = await CreateHarnessAsync(permitLimit: 1);
        using (var career = SubmissionTestSupport.CreateCareerApplicationMessage(
                   CareerSlug,
                   Guid.NewGuid(),
                   SubmissionTestSupport.BaseCareerScalars()))
        using (var first = await harness.Client.SendAsync(career))
        {
            Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        }

        using (var blocked = SubmissionTestSupport.CreateCareerApplicationMessage(
                   CareerSlug,
                   Guid.NewGuid(),
                   SubmissionTestSupport.BaseCareerScalars()))
        using (var blockedResponse = await harness.Client.SendAsync(blocked))
        {
            Assert.Equal((HttpStatusCode)429, blockedResponse.StatusCode);
        }

        using var service = SubmissionTestSupport.CreateServiceRequestMessage(
            Guid.NewGuid(),
            SubmissionTestSupport.BaseServiceScalars(DepartmentSeedData.ItSolutionsSlug));
        using var serviceResponse = await harness.Client.SendAsync(service);
        Assert.Equal(HttpStatusCode.Created, serviceResponse.StatusCode);
    }

    [Fact]
    public async Task Service_exhaustion_does_not_consume_career_permits()
    {
        await using var harness = await CreateHarnessAsync(permitLimit: 1);
        using (var service = SubmissionTestSupport.CreateServiceRequestMessage(
                   Guid.NewGuid(),
                   SubmissionTestSupport.BaseServiceScalars(DepartmentSeedData.ItSolutionsSlug)))
        using (var first = await harness.Client.SendAsync(service))
        {
            Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        }

        using (var blocked = SubmissionTestSupport.CreateServiceRequestMessage(
                   Guid.NewGuid(),
                   SubmissionTestSupport.BaseServiceScalars(DepartmentSeedData.ItSolutionsSlug)))
        using (var blockedResponse = await harness.Client.SendAsync(blocked))
        {
            Assert.Equal((HttpStatusCode)429, blockedResponse.StatusCode);
        }

        using var career = SubmissionTestSupport.CreateCareerApplicationMessage(
            CareerSlug,
            Guid.NewGuid(),
            SubmissionTestSupport.BaseCareerScalars());
        using var careerResponse = await harness.Client.SendAsync(career);
        Assert.Equal(HttpStatusCode.Created, careerResponse.StatusCode);
    }

    [Fact]
    public async Task Global_limiter_applies_across_career_and_service()
    {
        await using var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(
            _fixture.ConnectionString,
            new SubmissionTestHostOptions
            {
                ExtraConfiguration = new Dictionary<string, string?>
                {
                    ["Submissions:RateLimiting:Global:PermitLimit"] = "1",
                    ["Submissions:RateLimiting:CareerApplications:PermitLimit"] = "100",
                    ["Submissions:RateLimiting:ServiceRequests:PermitLimit"] = "100",
                },
            });
        await SubmissionTestSupport.SeedOpportunityAsync(harness.Factory.Services, CareerSlug);
        using (var career = SubmissionTestSupport.CreateCareerApplicationMessage(
                   CareerSlug,
                   Guid.NewGuid(),
                   SubmissionTestSupport.BaseCareerScalars()))
        using (var first = await harness.Client.SendAsync(career))
        {
            Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        }

        using var service = SubmissionTestSupport.CreateServiceRequestMessage(
            Guid.NewGuid(),
            SubmissionTestSupport.BaseServiceScalars(DepartmentSeedData.ItSolutionsSlug));
        using var serviceResponse = await harness.Client.SendAsync(service);
        Assert.Equal((HttpStatusCode)429, serviceResponse.StatusCode);
    }

    [Fact]
    public async Task Upload_concurrency_limit_rejects_second_inflight_upload()
    {
        await using var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(
            _fixture.ConnectionString,
            new SubmissionTestHostOptions
            {
                ExtraConfiguration = new Dictionary<string, string?>
                {
                    ["Submissions:RateLimiting:UploadConcurrency:PermitLimit"] = "1",
                },
            });
        await SubmissionTestSupport.SeedOpportunityAsync(harness.Factory.Services, CareerSlug);
        harness.Controls.PostBlobStageBarrier = new ManualResetEventSlim(false);
        harness.Controls.BlobStageReached = new ManualResetEventSlim(false);
        var firstTask = harness.Client.SendAsync(
            SubmissionTestSupport.CreateCareerApplicationMessage(
                CareerSlug,
                Guid.NewGuid(),
                SubmissionTestSupport.BaseCareerScalars()));
        Assert.True(harness.Controls.WaitForBlobStageReached(TimeSpan.FromSeconds(30)));
        using var secondResponse = await harness.Client.SendAsync(
            SubmissionTestSupport.CreateCareerApplicationMessage(
                CareerSlug,
                Guid.NewGuid(),
                SubmissionTestSupport.BaseCareerScalars()));
        harness.Controls.PostBlobStageBarrier.Set();
        using var firstResponse = await firstTask;
        Assert.Equal(HttpStatusCode.Created, firstResponse.StatusCode);
        Assert.Equal((HttpStatusCode)429, secondResponse.StatusCode);
    }

    [Fact]
    public async Task Global_upload_concurrency_covers_career_and_service_together()
    {
        await using var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(
            _fixture.ConnectionString,
            new SubmissionTestHostOptions
            {
                ExtraConfiguration = new Dictionary<string, string?>
                {
                    ["Submissions:RateLimiting:UploadConcurrency:PermitLimit"] = "1",
                    ["Submissions:RateLimiting:CareerApplications:PermitLimit"] = "100",
                    ["Submissions:RateLimiting:ServiceRequests:PermitLimit"] = "100",
                    ["Submissions:RateLimiting:Global:PermitLimit"] = "100",
                },
            });
        await SubmissionTestSupport.SeedOpportunityAsync(harness.Factory.Services, CareerSlug);
        harness.Controls.PostBlobStageBarrier = new ManualResetEventSlim(false);
        harness.Controls.BlobStageReached = new ManualResetEventSlim(false);
        var careerTask = harness.Client.SendAsync(
            SubmissionTestSupport.CreateCareerApplicationMessage(
                CareerSlug,
                Guid.NewGuid(),
                SubmissionTestSupport.BaseCareerScalars()));
        Assert.True(harness.Controls.WaitForBlobStageReached(TimeSpan.FromSeconds(30)));
        using var serviceResponse = await harness.Client.SendAsync(
            SubmissionTestSupport.CreateServiceRequestMessage(
                Guid.NewGuid(),
                SubmissionTestSupport.BaseServiceScalars(DepartmentSeedData.ItSolutionsSlug)));
        harness.Controls.PostBlobStageBarrier.Set();
        using var careerResponse = await careerTask;
        Assert.Equal(HttpStatusCode.Created, careerResponse.StatusCode);
        Assert.Equal((HttpStatusCode)429, serviceResponse.StatusCode);
    }

    [Fact]
    public async Task Permits_release_after_validation_failure_allow_next_request()
    {
        await using var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(
            _fixture.ConnectionString,
            new SubmissionTestHostOptions
            {
                ExtraConfiguration = new Dictionary<string, string?>
                {
                    ["Submissions:RateLimiting:UploadConcurrency:PermitLimit"] = "1",
                },
            });
        await SubmissionTestSupport.SeedOpportunityAsync(harness.Factory.Services, CareerSlug);
        var invalid = SubmissionTestSupport.BaseCareerScalars();
        invalid[SubmissionFieldNames.Email] = "not-an-email";
        using (var failed = SubmissionTestSupport.CreateCareerApplicationMessage(
                   CareerSlug,
                   Guid.NewGuid(),
                   invalid))
        using (var failedResponse = await harness.Client.SendAsync(failed))
        {
            Assert.Equal(HttpStatusCode.BadRequest, failedResponse.StatusCode);
        }

        using var success = SubmissionTestSupport.CreateCareerApplicationMessage(
            CareerSlug,
            Guid.NewGuid(),
            SubmissionTestSupport.BaseCareerScalars());
        using var successResponse = await harness.Client.SendAsync(success);
        Assert.Equal(HttpStatusCode.Created, successResponse.StatusCode);
    }

    [Fact]
    public async Task Permits_release_after_blob_stage_timeout()
    {
        await using var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(
            _fixture.ConnectionString,
            new SubmissionTestHostOptions
            {
                ExtraConfiguration = new Dictionary<string, string?>
                {
                    ["Submissions:RateLimiting:UploadConcurrency:PermitLimit"] = "1",
                    ["Submissions:Blob:StageTimeoutSeconds"] = "1",
                },
            });
        await SubmissionTestSupport.SeedOpportunityAsync(harness.Factory.Services, CareerSlug);
        harness.Controls.BlobStageDelay = TimeSpan.FromSeconds(5);
        using (var timedOut = SubmissionTestSupport.CreateCareerApplicationMessage(
                   CareerSlug,
                   Guid.NewGuid(),
                   SubmissionTestSupport.BaseCareerScalars()))
        using (var timedOutResponse = await harness.Client.SendAsync(timedOut))
        {
            Assert.Equal(HttpStatusCode.ServiceUnavailable, timedOutResponse.StatusCode);
        }

        harness.Controls.BlobStageDelay = null;
        using var next = SubmissionTestSupport.CreateCareerApplicationMessage(
            CareerSlug,
            Guid.NewGuid(),
            SubmissionTestSupport.BaseCareerScalars());
        using var nextResponse = await harness.Client.SendAsync(next);
        Assert.Equal(HttpStatusCode.Created, nextResponse.StatusCode);
    }

    [Fact]
    public async Task Malformed_queue_limit_fails_closed()
    {
        await using var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(
            _fixture.ConnectionString,
            new SubmissionTestHostOptions
            {
                ExtraConfiguration = new Dictionary<string, string?>
                {
                    ["Submissions:RateLimiting:UploadConcurrency:QueueLimit"] = "1",
                },
            });
        using var settings = await harness.Client.GetAsync("/api/v1/submission-settings");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, settings.StatusCode);
        using var request = SubmissionTestSupport.CreateServiceRequestMessage(
            Guid.NewGuid(),
            SubmissionTestSupport.BaseServiceScalars(DepartmentSeedData.ItSolutionsSlug));
        using var response = await harness.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    private async Task<SubmissionMigratedHarness> CreateHarnessAsync(int permitLimit)
    {
        var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(
            _fixture.ConnectionString,
            new SubmissionTestHostOptions
            {
                ExtraConfiguration = new Dictionary<string, string?>
                {
                    ["Submissions:RateLimiting:CareerApplications:PermitLimit"] = permitLimit.ToString(),
                    ["Submissions:RateLimiting:ServiceRequests:PermitLimit"] = permitLimit.ToString(),
                },
            });
        await SubmissionTestSupport.SeedOpportunityAsync(harness.Factory.Services, CareerSlug);
        return harness;
    }
}
