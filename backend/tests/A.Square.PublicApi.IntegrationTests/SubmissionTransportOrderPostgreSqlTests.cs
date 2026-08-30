using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using A.Square.PublicApi.Modules.Departments.Infrastructure;
using A.Square.PublicApi.Modules.Submissions.Application;
using A.Square.PublicApi.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.PublicApi.IntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class SubmissionTransportOrderPostgreSqlTests
{
    private const string OpenSlug = "wp13-order-opportunity";
    private readonly PostgreSqlFixture _fixture;

    public SubmissionTransportOrderPostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Invalid_media_type_rejects_before_siteverify_and_body()
    {
        await using var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(_fixture.ConnectionString);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/service-requests")
        {
            Content = new StringContent("not-multipart"),
        };
        request.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        request.Headers.TryAddWithoutValidation("X-ASQ-Turnstile-Token", SubmissionTestSupport.TurnstileToken);

        using var response = await harness.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, harness.TurnstileSpy.VerifyCount);
        Assert.Equal(0, harness.Trace.Count("BodyRead"));
        Assert.Equal(0, harness.Trace.Count("Siteverify"));
        Assert.Equal(0, harness.BlobSpy.StageCount);
    }

    [Fact]
    public async Task Missing_turnstile_header_rejects_before_siteverify()
    {
        await using var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(_fixture.ConnectionString);
        var content = new MultipartFormDataContent();
        content.Add(new StringContent("x"), "requesterName");
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/service-requests")
        {
            Content = content,
        };
        request.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());

        using var response = await harness.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, harness.TurnstileSpy.VerifyCount);
        Assert.Equal(0, harness.Trace.Count("BodyRead"));
    }

    [Fact]
    public async Task Permit_rejection_skips_siteverify_body_blob_and_writes()
    {
        await using var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(
            _fixture.ConnectionString,
            new SubmissionTestHostOptions { RejectPermits = true });
        using var request = SubmissionTestSupport.CreateServiceRequestMessage(
            Guid.NewGuid(),
            SubmissionTestSupport.BaseServiceScalars(DepartmentSeedData.ItSolutionsSlug));

        using var response = await harness.Client.SendAsync(request);
        Assert.Equal((HttpStatusCode)429, response.StatusCode);
        Assert.Equal(0, harness.TurnstileSpy.VerifyCount);
        Assert.Equal(0, harness.Trace.Count("BodyRead"));
        Assert.Equal(0, harness.BlobSpy.StageCount);
        Assert.Equal(0, harness.Trace.Count("Insert"));
    }

    [Fact]
    public async Task Siteverify_failure_skips_body_blob_and_selection_reads()
    {
        await using var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(_fixture.ConnectionString);
        harness.TurnstileSpy.Fail = true;
        using var request = SubmissionTestSupport.CreateServiceRequestMessage(
            Guid.NewGuid(),
            SubmissionTestSupport.BaseServiceScalars(DepartmentSeedData.ItSolutionsSlug));

        using var response = await harness.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(1, harness.Trace.Count("Siteverify"));
        Assert.Equal(0, harness.Trace.Count("BodyRead"));
        Assert.Equal(0, harness.Trace.Count("DepartmentRead"));
        Assert.Equal(0, harness.BlobSpy.StageCount);
        Assert.Equal(0, harness.Trace.Count("Insert"));
    }

    [Fact]
    public async Task Career_order_is_siteverify_then_opportunity_then_body_then_blob_then_insert()
    {
        await using var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(_fixture.ConnectionString);
        await SubmissionTestSupport.SeedOpportunityAsync(harness.Factory.Services, OpenSlug);
        using var request = SubmissionTestSupport.CreateCareerApplicationMessage(
            OpenSlug,
            Guid.NewGuid(),
            SubmissionTestSupport.BaseCareerScalars());

        using var response = await harness.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        Assert.True(harness.Trace.IndexOf("Permit") < harness.Trace.IndexOf("Siteverify"));
        Assert.True(harness.Trace.IndexOf("Siteverify") < harness.Trace.IndexOf("OpportunityRead"));
        Assert.True(harness.Trace.IndexOf("OpportunityRead") < harness.Trace.IndexOf("BodyRead"));
        Assert.True(harness.Trace.IndexOf("BodyRead") < harness.Trace.IndexOf("BlobStage"));
        Assert.True(harness.Trace.IndexOf("BlobStage") < harness.Trace.IndexOf("Insert"));
        AssertSpoolsCleaned(harness);
    }

    [Fact]
    public async Task Service_order_reads_department_only_after_body()
    {
        await using var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(_fixture.ConnectionString);
        using var request = SubmissionTestSupport.CreateServiceRequestMessage(
            Guid.NewGuid(),
            SubmissionTestSupport.BaseServiceScalars(DepartmentSeedData.ItSolutionsSlug));

        using var response = await harness.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        Assert.True(harness.Trace.IndexOf("Siteverify") < harness.Trace.IndexOf("BodyRead"));
        Assert.True(harness.Trace.IndexOf("BodyRead") < harness.Trace.IndexOf("DepartmentRead"));
        Assert.Equal(0, harness.Trace.Count("BlobStage"));
        Assert.True(harness.Trace.IndexOf("DepartmentRead") < harness.Trace.IndexOf("Insert"));
        AssertSpoolsCleaned(harness);
    }

    [Fact]
    public async Task Service_mismatch_rejects_after_body_without_blob_or_insert()
    {
        await using var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(_fixture.ConnectionString);
        using var request = SubmissionTestSupport.CreateServiceRequestMessage(
            Guid.NewGuid(),
            SubmissionTestSupport.BaseServiceScalars(
                DepartmentSeedData.ItSolutionsSlug,
                ServiceSeedData.DigitalGrowthAndCampaignsSlug));

        using var response = await harness.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.True(harness.Trace.IndexOf("BodyRead") < harness.Trace.IndexOf("DepartmentRead"));
        Assert.Equal(0, harness.BlobSpy.StageCount);
        Assert.Equal(0, harness.Trace.Count("Insert"));
        AssertSpoolsCleaned(harness);
    }

    [Fact]
    public async Task File_before_scalar_multipart_still_validates_and_cleans_spool()
    {
        await using var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(_fixture.ConnectionString);
        var content = new MultipartFormDataContent();
        var part = new ByteArrayContent(SubmissionTestSupport.MinimalPdfBytes());
        part.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        content.Add(part, "attachments", "brief.pdf");
        foreach (var (key, value) in SubmissionTestSupport.BaseServiceScalars(DepartmentSeedData.ItSolutionsSlug))
        {
            content.Add(new StringContent(value), key);
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/service-requests")
        {
            Content = content,
        };
        request.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        request.Headers.TryAddWithoutValidation("X-ASQ-Turnstile-Token", SubmissionTestSupport.TurnstileToken);

        using var response = await harness.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(1, harness.BlobSpy.StageCount);
        AssertSpoolsCleaned(harness);
    }

    [Fact]
    public async Task Concurrent_identical_service_requests_accept_one_row()
    {
        await using var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(_fixture.ConnectionString);
        var key = Guid.NewGuid();
        using var first = SubmissionTestSupport.CreateServiceRequestMessage(
            key,
            SubmissionTestSupport.BaseServiceScalars(DepartmentSeedData.ItSolutionsSlug));
        using var second = SubmissionTestSupport.CreateServiceRequestMessage(
            key,
            SubmissionTestSupport.BaseServiceScalars(DepartmentSeedData.ItSolutionsSlug));

        var responses = await Task.WhenAll(
            harness.Client.SendAsync(first),
            harness.Client.SendAsync(second));
        Assert.All(responses, response => Assert.Equal(HttpStatusCode.Created, response.StatusCode));
        foreach (var response in responses)
        {
            response.Dispose();
        }

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        Assert.Equal(1, await db.Set<A.Square.PublicApi.Modules.Submissions.Domain.ServiceRequest>()
            .CountAsync(CancellationToken.None));
        Assert.Equal(2, await db.Set<A.Square.PublicApi.Modules.Submissions.Domain.NotificationOutbox>()
            .CountAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Switches_alone_cannot_enable_without_launch_capabilities()
    {
        await using var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(
            _fixture.ConnectionString,
            new SubmissionTestHostOptions { OverrideLaunchCapabilities = false });
        using var settings = await harness.Client.GetAsync("/api/v1/submission-settings");
        var body = await settings.Content.ReadAsStringAsync();
        using var document = JsonDocument.Parse(body);
        Assert.False(document.RootElement.GetProperty("careerApplications").GetProperty("enabled").GetBoolean());
        Assert.False(document.RootElement.GetProperty("serviceRequests").GetProperty("enabled").GetBoolean());

        using var request = SubmissionTestSupport.CreateServiceRequestMessage(
            Guid.NewGuid(),
            SubmissionTestSupport.BaseServiceScalars(DepartmentSeedData.ItSolutionsSlug));
        using var response = await harness.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal(0, harness.TurnstileSpy.VerifyCount);
        Assert.Equal(0, harness.Trace.Count("BodyRead"));
    }

    [Fact]
    public async Task Disabled_switches_skip_permits_siteverify_and_body()
    {
        await using var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(
            _fixture.ConnectionString,
            new SubmissionTestHostOptions { CareerEnabled = false, ServiceEnabled = false });
        using var request = SubmissionTestSupport.CreateServiceRequestMessage(
            Guid.NewGuid(),
            SubmissionTestSupport.BaseServiceScalars(DepartmentSeedData.ItSolutionsSlug));

        using var response = await harness.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal(0, harness.Trace.Count("Permit"));
        Assert.Equal(0, harness.TurnstileSpy.VerifyCount);
        Assert.Equal(0, harness.Trace.Count("BodyRead"));
        Assert.Equal(0, harness.BlobSpy.StageCount);
    }

    [Fact]
    public async Task Configuration_bound_limiter_rejects_second_request_before_siteverify()
    {
        await using var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(
            _fixture.ConnectionString,
            new SubmissionTestHostOptions
            {
                ExtraConfiguration = new Dictionary<string, string?>
                {
                    ["Submissions:RateLimiting:Global:PermitLimit"] = "1",
                },
            });
        using var first = SubmissionTestSupport.CreateServiceRequestMessage(
            Guid.NewGuid(),
            SubmissionTestSupport.BaseServiceScalars(DepartmentSeedData.ItSolutionsSlug));
        using var firstResponse = await harness.Client.SendAsync(first);
        Assert.Equal(HttpStatusCode.Created, firstResponse.StatusCode);
        Assert.Equal(1, harness.TurnstileSpy.VerifyCount);

        using var second = SubmissionTestSupport.CreateServiceRequestMessage(
            Guid.NewGuid(),
            SubmissionTestSupport.BaseServiceScalars(DepartmentSeedData.ItSolutionsSlug));
        using var secondResponse = await harness.Client.SendAsync(second);
        Assert.Equal((HttpStatusCode)429, secondResponse.StatusCode);
        Assert.Equal(1, harness.TurnstileSpy.VerifyCount);
        Assert.Equal(0, harness.BlobSpy.StageCount);
    }

    [Fact]
    public async Task Duplicate_turnstile_header_is_rejected_before_siteverify()
    {
        await using var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(_fixture.ConnectionString);
        var content = new MultipartFormDataContent();
        content.Add(new StringContent("x"), "requesterName");
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/service-requests")
        {
            Content = content,
        };
        request.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        request.Headers.TryAddWithoutValidation("X-ASQ-Turnstile-Token", "token-one");
        request.Headers.TryAddWithoutValidation("X-ASQ-Turnstile-Token", "token-two");

        using var response = await harness.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, harness.TurnstileSpy.VerifyCount);
        Assert.Equal(0, harness.Trace.Count("BodyRead"));
    }

    [Fact]
    public async Task Real_siteverify_wrong_hostname_fails_closed_before_body()
    {
        var handler = new FakeTurnstileHandler
        {
            Json = $$"""
                {"success":true,"action":"service-request","hostname":"evil.test","challenge_ts":"{{DateTimeOffset.UtcNow:O}}"}
                """,
        };
        await using var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(
            _fixture.ConnectionString,
            new SubmissionTestHostOptions
            {
                UseSpyTurnstile = false,
                TurnstileHttpHandler = handler,
                ExtraConfiguration = new Dictionary<string, string?>
                {
                    ["Submissions:Turnstile:ExpectedHostnames:0"] = "asquare.test",
                },
            });
        using var request = SubmissionTestSupport.CreateServiceRequestMessage(
            Guid.NewGuid(),
            SubmissionTestSupport.BaseServiceScalars(DepartmentSeedData.ItSolutionsSlug));

        using var response = await harness.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(1, harness.Trace.Count("Siteverify"));
        Assert.Equal(0, harness.Trace.Count("BodyRead"));
        Assert.Equal(0, harness.BlobSpy.StageCount);
    }

    [Fact]
    public async Task Persistence_failure_after_service_attachment_staging_compensates()
    {
        await using var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(
            _fixture.ConnectionString,
            new SubmissionTestHostOptions { FailNextInsert = true });
        var files = new[]
        {
            ("attachments", SubmissionTestSupport.MinimalPdfBytes(), "brief.pdf", "application/pdf"),
        };
        using var request = SubmissionTestSupport.CreateServiceRequestMessage(
            Guid.NewGuid(),
            SubmissionTestSupport.BaseServiceScalars(DepartmentSeedData.ItSolutionsSlug),
            files);

        using var response = await harness.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal(1, harness.BlobSpy.StageCount);
        Assert.True(harness.Trace.Count("BlobDelete") >= 1);
        AssertSpoolsCleaned(harness);
    }

    [Fact]
    public async Task Oversized_turnstile_token_is_rejected_before_siteverify()
    {
        await using var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(_fixture.ConnectionString);
        var content = new MultipartFormDataContent();
        content.Add(new StringContent("x"), "requesterName");
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/service-requests")
        {
            Content = content,
        };
        request.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        request.Headers.TryAddWithoutValidation("X-ASQ-Turnstile-Token", new string('t', 2049));

        using var response = await harness.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, harness.TurnstileSpy.VerifyCount);
    }

    [Fact]
    public async Task Multipart_turnstile_field_is_rejected()
    {
        await using var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(_fixture.ConnectionString);
        var scalars = SubmissionTestSupport.BaseServiceScalars(DepartmentSeedData.ItSolutionsSlug);
        scalars["cf-turnstile-response"] = "widget-token";
        using var request = SubmissionTestSupport.CreateServiceRequestMessage(Guid.NewGuid(), scalars);

        using var response = await harness.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, harness.BlobSpy.StageCount);
        AssertSpoolsCleaned(harness);
    }

    [Fact]
    public async Task Six_attachments_exceed_count_limit()
    {
        await using var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(_fixture.ConnectionString);
        var files = Enumerable.Range(0, 6)
            .Select(index => (
                "attachments",
                SubmissionTestSupport.MinimalPdfBytes(),
                $"file{index}.pdf",
                "application/pdf"))
            .ToArray();
        using var request = SubmissionTestSupport.CreateServiceRequestMessage(
            Guid.NewGuid(),
            SubmissionTestSupport.BaseServiceScalars(DepartmentSeedData.ItSolutionsSlug),
            files);

        using var response = await harness.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
        Assert.Equal(0, harness.BlobSpy.StageCount);
        AssertSpoolsCleaned(harness);
    }

    private static void AssertSpoolsCleaned(SubmissionMigratedHarness harness)
    {
        foreach (var directory in harness.Trace.SpoolDirectories)
        {
            Assert.False(Directory.Exists(directory));
        }
    }
}
