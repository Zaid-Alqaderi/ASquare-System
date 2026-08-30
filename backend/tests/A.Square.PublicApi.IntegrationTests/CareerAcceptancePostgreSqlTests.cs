using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using A.Square.PublicApi.Modules.Careers.Domain;
using A.Square.PublicApi.Modules.Submissions.Application;
using A.Square.PublicApi.Modules.Submissions.Domain;
using A.Square.PublicApi.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.PublicApi.IntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class CareerAcceptancePostgreSqlTests
{
    private const string OpenSlug = "wp13-open-opportunity";
    private const string ClosedSlug = "wp13-closed-opportunity";
    private readonly PostgreSqlFixture _fixture;

    public CareerAcceptancePostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Valid_career_submission_persists_pending_scan_receipt_only_and_safe_201()
    {
        await using var harness = await CreateCareerHarnessAsync();
        var key = Guid.NewGuid();
        using var request = SubmissionTestSupport.CreateCareerApplicationMessage(
            OpenSlug,
            key,
            SubmissionTestSupport.BaseCareerScalars());

        using var response = await harness.Client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Null(response.Headers.Location);
        AssertNoStore(response.Headers.CacheControl);
        AssertSafeAcceptance(body);

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        var application = await db.Set<CareerApplication>().SingleAsync(CancellationToken.None);
        Assert.Equal(SubmissionSecurityStatuses.PendingScan, application.SecurityStatus);
        Assert.Null(application.BusinessStatus);
        Assert.Equal(key, application.IdempotencyKey);
        Assert.False(string.IsNullOrWhiteSpace(application.RequestFingerprint));
        Assert.Equal(64, application.RequestFingerprint.Length);
        Assert.StartsWith("ASQ-", application.ReferenceCode, StringComparison.Ordinal);

        var cv = await db.Set<CvFile>().SingleAsync(CancellationToken.None);
        Assert.Equal(FileScanStatuses.Pending, cv.ScanStatus);
        Assert.Equal(application.Id, cv.ApplicationId);
        Assert.Equal(64, cv.Checksum.Length);
        Assert.True(Guid.TryParse(cv.StorageKey, out _));
        Assert.DoesNotContain("@", cv.StorageKey, StringComparison.Ordinal);
        Assert.DoesNotContain("cv.pdf", cv.StorageKey, StringComparison.Ordinal);

        var outbox = await db.Set<NotificationOutbox>().ToListAsync(CancellationToken.None);
        Assert.Single(outbox);
        Assert.Equal(NotificationTypes.CareerApplicationReceipt, outbox[0].NotificationType);
        Assert.Empty(await db.Set<CareerApplicationStatusHistory>().ToListAsync(CancellationToken.None));
        Assert.Equal(1, harness.BlobSpy.StageCount);
        Assert.Equal("career-application", harness.TurnstileSpy.LastAction);
    }

    [Fact]
    public async Task Unknown_opportunity_slug_is_conflict_without_blob_or_body()
    {
        await using var harness = await CreateCareerHarnessAsync();
        using var request = SubmissionTestSupport.CreateCareerApplicationMessage(
            "missing-opportunity",
            Guid.NewGuid(),
            SubmissionTestSupport.BaseCareerScalars());

        using var response = await harness.Client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        using var document = JsonDocument.Parse(body);
        Assert.Equal("ASQ-OPPORTUNITY-CLOSED", document.RootElement.GetProperty("errorCode").GetString());
        Assert.Equal(0, harness.Trace.Count("BodyRead"));
        Assert.Equal(0, harness.BlobSpy.StageCount);
        await AssertNoCareerRowsAsync(harness);
    }

    [Fact]
    public async Task Closed_opportunity_is_conflict_without_blob_or_acceptance()
    {
        await using var harness = await CreateCareerHarnessAsync();
        using var request = SubmissionTestSupport.CreateCareerApplicationMessage(
            ClosedSlug,
            Guid.NewGuid(),
            SubmissionTestSupport.BaseCareerScalars());

        using var response = await harness.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(0, harness.BlobSpy.StageCount);
        await AssertNoCareerRowsAsync(harness);
    }

    [Fact]
    public async Task Missing_cv_is_validation()
    {
        await using var harness = await CreateCareerHarnessAsync();
        var content = new MultipartFormDataContent();
        foreach (var (key, value) in SubmissionTestSupport.BaseCareerScalars())
        {
            content.Add(new StringContent(value), key);
        }

        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"/api/v1/career-opportunities/{OpenSlug}/applications")
        {
            Content = content,
        };
        request.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        request.Headers.TryAddWithoutValidation("X-ASQ-Turnstile-Token", SubmissionTestSupport.TurnstileToken);

        using var response = await harness.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, harness.BlobSpy.StageCount);
        AssertSpoolsCleaned(harness);
    }

    [Fact]
    public async Task Invalid_privacy_version_is_validation()
    {
        await using var harness = await CreateCareerHarnessAsync();
        var scalars = SubmissionTestSupport.BaseCareerScalars();
        scalars[SubmissionFieldNames.PrivacyPolicyVersion] = "privacy-1999-01-01-v1";
        using var request = SubmissionTestSupport.CreateCareerApplicationMessage(
            OpenSlug,
            Guid.NewGuid(),
            scalars);

        using var response = await harness.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, harness.BlobSpy.StageCount);
        AssertSpoolsCleaned(harness);
    }

    [Fact]
    public async Task Renamed_zip_cv_is_unsupported_type()
    {
        await using var harness = await CreateCareerHarnessAsync();
        using var request = SubmissionTestSupport.CreateCareerApplicationMessage(
            OpenSlug,
            Guid.NewGuid(),
            SubmissionTestSupport.BaseCareerScalars(),
            SubmissionTestSupport.MinimalDocxBytes(),
            "cv.pdf",
            "application/pdf");

        using var response = await harness.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, response.StatusCode);
        Assert.Equal(0, harness.BlobSpy.StageCount);
        AssertSpoolsCleaned(harness);
    }

    [Fact]
    public async Task Duplicate_cv_is_validation()
    {
        await using var harness = await CreateCareerHarnessAsync();
        var content = new MultipartFormDataContent();
        foreach (var (key, value) in SubmissionTestSupport.BaseCareerScalars())
        {
            content.Add(new StringContent(value), key);
        }

        var first = new ByteArrayContent(SubmissionTestSupport.MinimalPdfBytes());
        first.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        content.Add(first, SubmissionFieldNames.Cv, "cv.pdf");
        var second = new ByteArrayContent(SubmissionTestSupport.MinimalPdfBytes());
        second.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        content.Add(second, SubmissionFieldNames.Cv, "cv2.pdf");

        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"/api/v1/career-opportunities/{OpenSlug}/applications")
        {
            Content = content,
        };
        request.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        request.Headers.TryAddWithoutValidation("X-ASQ-Turnstile-Token", SubmissionTestSupport.TurnstileToken);

        using var response = await harness.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, harness.BlobSpy.StageCount);
        AssertSpoolsCleaned(harness);
    }

    [Fact]
    public async Task Invalid_consent_is_validation()
    {
        await using var harness = await CreateCareerHarnessAsync();
        var scalars = SubmissionTestSupport.BaseCareerScalars();
        scalars[SubmissionFieldNames.PrivacyConsent] = "false";
        using var request = SubmissionTestSupport.CreateCareerApplicationMessage(
            OpenSlug,
            Guid.NewGuid(),
            scalars);

        using var response = await harness.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, harness.BlobSpy.StageCount);
        AssertSpoolsCleaned(harness);
    }

    [Fact]
    public async Task Draft_opportunity_is_conflict_without_body()
    {
        const string draftSlug = "wp13-draft-opportunity";
        await using var harness = await CreateCareerHarnessAsync();
        await SubmissionTestSupport.SeedOpportunityAsync(
            harness.Factory.Services,
            draftSlug,
            CareerOpportunityStatuses.Draft);
        using var request = SubmissionTestSupport.CreateCareerApplicationMessage(
            draftSlug,
            Guid.NewGuid(),
            SubmissionTestSupport.BaseCareerScalars());

        using var response = await harness.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(0, harness.Trace.Count("BodyRead"));
        Assert.Equal(0, harness.BlobSpy.StageCount);
    }

    [Fact]
    public async Task Future_published_opportunity_is_conflict_without_body()
    {
        const string futureSlug = "wp13-future-opportunity";
        await using var harness = await CreateCareerHarnessAsync();
        await SubmissionTestSupport.SeedOpportunityAsync(
            harness.Factory.Services,
            futureSlug,
            CareerOpportunityStatuses.Open,
            DateTimeOffset.UtcNow.AddDays(1));
        using var request = SubmissionTestSupport.CreateCareerApplicationMessage(
            futureSlug,
            Guid.NewGuid(),
            SubmissionTestSupport.BaseCareerScalars());

        using var response = await harness.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(0, harness.Trace.Count("BodyRead"));
        Assert.Equal(0, harness.BlobSpy.StageCount);
    }

    [Fact]
    public async Task Expired_deadline_is_conflict_without_body()
    {
        const string expiredSlug = "wp13-expired-opportunity";
        await using var harness = await CreateCareerHarnessAsync();
        await SubmissionTestSupport.SeedOpportunityAsync(
            harness.Factory.Services,
            expiredSlug,
            CareerOpportunityStatuses.Open,
            deadline: DateTimeOffset.UtcNow.AddDays(-1));
        using var request = SubmissionTestSupport.CreateCareerApplicationMessage(
            expiredSlug,
            Guid.NewGuid(),
            SubmissionTestSupport.BaseCareerScalars());

        using var response = await harness.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(0, harness.Trace.Count("BodyRead"));
        Assert.Equal(0, harness.BlobSpy.StageCount);
    }

    [Fact]
    public async Task Oversized_cv_is_file_too_large()
    {
        await using var harness = await CreateCareerHarnessAsync();
        var oversized = new byte[SubmissionLimits.MaxCareerCvBytes + 1];
        "%PDF-1.4"u8.CopyTo(oversized);
        using var request = SubmissionTestSupport.CreateCareerApplicationMessage(
            OpenSlug,
            Guid.NewGuid(),
            SubmissionTestSupport.BaseCareerScalars(),
            oversized,
            "cv.pdf",
            "application/pdf");

        using var response = await harness.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
        Assert.Equal(0, harness.BlobSpy.StageCount);
        AssertSpoolsCleaned(harness);
    }

    [Fact]
    public async Task Reference_code_collision_retries_and_accepts_once()
    {
        const string colliding = "ASQ-AAAA-AAAA-AAAA-AAA1";
        const string unique = "ASQ-AAAA-AAAA-AAAA-AAA2";
        var generator = new QueuedReferenceCodeGenerator(colliding, unique);
        await using var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(
            _fixture.ConnectionString,
            new SubmissionTestHostOptions { ReferenceCodes = generator });
        await SubmissionTestSupport.SeedOpportunityAsync(harness.Factory.Services, OpenSlug);

        await using (var scope = harness.Factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
            var opportunity = await db.Set<CareerOpportunity>().SingleAsync(item => item.Slug == OpenSlug);
            db.Set<CareerApplication>().Add(
                new CareerApplication
                {
                    Id = Guid.NewGuid(),
                    ReferenceCode = colliding,
                    IdempotencyKey = Guid.NewGuid(),
                    RequestFingerprint = new string('a', 64),
                    OpportunityId = opportunity.Id,
                    ApplicantName = "Existing",
                    Email = "existing@example.com",
                    SecurityStatus = SubmissionSecurityStatuses.PendingScan,
                    PrivacyConsentAt = DateTimeOffset.UtcNow,
                    PrivacyPolicyVersion = SubmissionTestSupport.PrivacyVersion,
                    CreatedAt = DateTimeOffset.UtcNow,
                });
            await db.SaveChangesAsync(CancellationToken.None);
        }

        using var request = SubmissionTestSupport.CreateCareerApplicationMessage(
            OpenSlug,
            Guid.NewGuid(),
            SubmissionTestSupport.BaseCareerScalars());
        using var response = await harness.Client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var document = JsonDocument.Parse(body);
        Assert.Equal(unique, document.RootElement.GetProperty("referenceCode").GetString());
    }

    [Fact]
    public async Task Same_key_same_fingerprint_replays_without_duplicate_rows_or_blob()
    {
        await using var harness = await CreateCareerHarnessAsync();
        var key = Guid.NewGuid();
        using var first = SubmissionTestSupport.CreateCareerApplicationMessage(
            OpenSlug,
            key,
            SubmissionTestSupport.BaseCareerScalars());
        using var firstResponse = await harness.Client.SendAsync(first);
        var firstBody = await firstResponse.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.Created, firstResponse.StatusCode);

        using var second = SubmissionTestSupport.CreateCareerApplicationMessage(
            OpenSlug,
            key,
            SubmissionTestSupport.BaseCareerScalars());
        using var secondResponse = await harness.Client.SendAsync(second);
        var secondBody = await secondResponse.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.Created, secondResponse.StatusCode);

        using var firstDocument = JsonDocument.Parse(firstBody);
        using var secondDocument = JsonDocument.Parse(secondBody);
        Assert.Equal(
            firstDocument.RootElement.GetProperty("referenceCode").GetString(),
            secondDocument.RootElement.GetProperty("referenceCode").GetString());

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        Assert.Equal(1, await db.Set<CareerApplication>().CountAsync(CancellationToken.None));
        Assert.Equal(1, await db.Set<CvFile>().CountAsync(CancellationToken.None));
        Assert.Equal(1, await db.Set<NotificationOutbox>().CountAsync(CancellationToken.None));
        Assert.Equal(1, harness.BlobSpy.StageCount);
        Assert.Equal(2, harness.TurnstileSpy.VerifyCount);
    }

    [Fact]
    public async Task Same_key_different_fingerprint_is_conflict_without_duplicate()
    {
        await using var harness = await CreateCareerHarnessAsync();
        var key = Guid.NewGuid();
        using var first = SubmissionTestSupport.CreateCareerApplicationMessage(
            OpenSlug,
            key,
            SubmissionTestSupport.BaseCareerScalars());
        using var firstResponse = await harness.Client.SendAsync(first);
        Assert.Equal(HttpStatusCode.Created, firstResponse.StatusCode);

        var other = SubmissionTestSupport.BaseCareerScalars();
        other[SubmissionFieldNames.FullName] = "Different Applicant";
        using var second = SubmissionTestSupport.CreateCareerApplicationMessage(OpenSlug, key, other);
        using var secondResponse = await harness.Client.SendAsync(second);
        var body = await secondResponse.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.Conflict, secondResponse.StatusCode);
        using var document = JsonDocument.Parse(body);
        Assert.Equal("ASQ-IDEMPOTENCY-CONFLICT", document.RootElement.GetProperty("errorCode").GetString());

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        Assert.Equal(1, await db.Set<CareerApplication>().CountAsync(CancellationToken.None));
        Assert.Equal(1, harness.BlobSpy.StageCount);
    }

    [Fact]
    public async Task Concurrent_identical_career_requests_accept_one_row()
    {
        await using var harness = await CreateCareerHarnessAsync();
        var key = Guid.NewGuid();
        using var first = SubmissionTestSupport.CreateCareerApplicationMessage(
            OpenSlug,
            key,
            SubmissionTestSupport.BaseCareerScalars());
        using var second = SubmissionTestSupport.CreateCareerApplicationMessage(
            OpenSlug,
            key,
            SubmissionTestSupport.BaseCareerScalars());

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

    [Fact]
    public async Task Persistence_failure_after_staging_compensates_and_accepts_nothing()
    {
        await using var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(
            _fixture.ConnectionString,
            new SubmissionTestHostOptions { FailNextInsert = true });
        await SubmissionTestSupport.SeedOpportunityAsync(harness.Factory.Services, OpenSlug);
        using var request = SubmissionTestSupport.CreateCareerApplicationMessage(
            OpenSlug,
            Guid.NewGuid(),
            SubmissionTestSupport.BaseCareerScalars());

        using var response = await harness.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal(1, harness.BlobSpy.StageCount);
        Assert.True(harness.Trace.Count("BlobDelete") >= 1);
        await AssertNoCareerRowsAsync(harness);
        AssertSpoolsCleaned(harness);
    }

    [Fact]
    public async Task Compensation_delete_failure_is_dependency_unavailable()
    {
        await using var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(
            _fixture.ConnectionString,
            new SubmissionTestHostOptions { FailNextInsert = true, FailBlobDelete = true });
        await SubmissionTestSupport.SeedOpportunityAsync(harness.Factory.Services, OpenSlug);
        using var request = SubmissionTestSupport.CreateCareerApplicationMessage(
            OpenSlug,
            Guid.NewGuid(),
            SubmissionTestSupport.BaseCareerScalars());

        using var response = await harness.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        await AssertNoCareerRowsAsync(harness);
    }

    private async Task<SubmissionMigratedHarness> CreateCareerHarnessAsync()
    {
        var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(_fixture.ConnectionString);
        await SubmissionTestSupport.SeedOpportunityAsync(harness.Factory.Services, OpenSlug);
        await SubmissionTestSupport.SeedOpportunityAsync(
            harness.Factory.Services,
            ClosedSlug,
            CareerOpportunityStatuses.Closed);
        return harness;
    }

    private static async Task AssertNoCareerRowsAsync(SubmissionMigratedHarness harness)
    {
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        Assert.Equal(0, await db.Set<CareerApplication>().CountAsync(CancellationToken.None));
        Assert.Equal(0, await db.Set<CvFile>().CountAsync(CancellationToken.None));
        Assert.Equal(0, await db.Set<NotificationOutbox>().CountAsync(CancellationToken.None));
    }

    private static void AssertSafeAcceptance(string body)
    {
        using var document = JsonDocument.Parse(body);
        var root = document.RootElement;
        Assert.False(string.IsNullOrWhiteSpace(root.GetProperty("referenceCode").GetString()));
        Assert.False(string.IsNullOrWhiteSpace(root.GetProperty("submittedAt").GetString()));
        Assert.Equal(SubmissionReceipts.Message, root.GetProperty("receiptMessage").GetString());
        Assert.Equal(3, root.EnumerateObject().Count());
        Assert.False(body.Contains("storageKey", StringComparison.OrdinalIgnoreCase));
        Assert.False(body.Contains("blob", StringComparison.OrdinalIgnoreCase));
        Assert.False(body.Contains("/api/v1/career-opportunities", StringComparison.Ordinal));
        Assert.False(body.Contains("Location", StringComparison.Ordinal));
    }

    private static void AssertNoStore(CacheControlHeaderValue? cacheControl)
    {
        Assert.NotNull(cacheControl);
        Assert.True(cacheControl!.NoStore);
    }

    private static void AssertSpoolsCleaned(SubmissionMigratedHarness harness)
    {
        foreach (var directory in harness.Trace.SpoolDirectories)
        {
            Assert.False(Directory.Exists(directory));
        }
    }
}
