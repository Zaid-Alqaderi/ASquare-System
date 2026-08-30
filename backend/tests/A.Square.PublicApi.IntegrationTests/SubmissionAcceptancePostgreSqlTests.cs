using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using A.Square.PublicApi.Modules.Departments.Infrastructure;
using A.Square.PublicApi.Modules.Submissions.Domain;
using A.Square.PublicApi.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.PublicApi.IntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class SubmissionAcceptancePostgreSqlTests
{
    private readonly PostgreSqlFixture _fixture;

    public SubmissionAcceptancePostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    private static Guid TestIdempotencyKey(int suffix) =>
        Guid.Parse($"00000000-0000-4000-8000-{suffix:D012}");

    [Fact]
    public async Task Department_only_zero_attachments_accepted_with_clean_submitted_outbox_and_no_blob()
    {
        await using var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(_fixture.ConnectionString);
        var idempotencyKey = TestIdempotencyKey(1);
        using var request = SubmissionTestSupport.CreateServiceRequestMessage(
            idempotencyKey,
            SubmissionTestSupport.BaseServiceScalars(DepartmentSeedData.ItSolutionsSlug));

        using var response = await harness.Client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        AssertNoStore(response.Headers.CacheControl);

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        var stored = await dbContext.Set<ServiceRequest>().SingleAsync(CancellationToken.None);
        Assert.Null(stored.ServiceId);
        Assert.Equal(DepartmentSeedData.ItSolutionsId, stored.DepartmentId);
        Assert.Equal(SubmissionSecurityStatuses.Clean, stored.SecurityStatus);
        Assert.Equal(ServiceRequestBusinessStatuses.Submitted, stored.BusinessStatus);

        var history = await dbContext.Set<ServiceRequestStatusHistory>().ToListAsync(CancellationToken.None);
        Assert.Single(history);
        Assert.Equal(ServiceRequestBusinessStatuses.Submitted, history[0].NewBusinessStatus);

        var outbox = await dbContext.Set<NotificationOutbox>().ToListAsync(CancellationToken.None);
        Assert.Equal(2, outbox.Count);
        Assert.Contains(outbox, row => row.NotificationType == NotificationTypes.ServiceRequestReceipt);
        Assert.Contains(outbox, row => row.NotificationType == NotificationTypes.ServiceRequestStaff);

        Assert.Equal(0, harness.BlobSpy.StageCount);
        Assert.Equal(1, harness.TurnstileSpy.VerifyCount);
        Assert.False(string.IsNullOrWhiteSpace(body));
    }

    [Fact]
    public async Task Department_only_with_attachment_accepted_pending_scan_receipt_only_no_staff()
    {
        await using var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(_fixture.ConnectionString);
        var idempotencyKey = TestIdempotencyKey(2);
        using var request = SubmissionTestSupport.CreateServiceRequestMessage(
            idempotencyKey,
            SubmissionTestSupport.BaseServiceScalars(DepartmentSeedData.ItSolutionsSlug),
            [
                (
                    "attachments",
                    SubmissionTestSupport.MinimalPdfBytes(),
                    "brief.pdf",
                    "application/pdf"),
            ]);

        using var response = await harness.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        var stored = await dbContext.Set<ServiceRequest>().SingleAsync(CancellationToken.None);
        Assert.Null(stored.ServiceId);
        Assert.Equal(SubmissionSecurityStatuses.PendingScan, stored.SecurityStatus);
        Assert.Null(stored.BusinessStatus);

        var attachments = await dbContext.Set<ServiceRequestAttachment>().ToListAsync(CancellationToken.None);
        Assert.Single(attachments);
        Assert.Equal(FileScanStatuses.Pending, attachments[0].ScanStatus);

        var outbox = await dbContext.Set<NotificationOutbox>().ToListAsync(CancellationToken.None);
        Assert.Single(outbox);
        Assert.Equal(NotificationTypes.ServiceRequestReceipt, outbox[0].NotificationType);

        Assert.Equal(1, harness.BlobSpy.StageCount);
        Assert.Empty(await dbContext.Set<ServiceRequestStatusHistory>().ToListAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Department_with_matching_service_persists_both_ids()
    {
        await using var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(_fixture.ConnectionString);
        var idempotencyKey = TestIdempotencyKey(3);
        using var request = SubmissionTestSupport.CreateServiceRequestMessage(
            idempotencyKey,
            SubmissionTestSupport.BaseServiceScalars(
                DepartmentSeedData.ItSolutionsSlug,
                ServiceSeedData.SoftwareEngineeringSlug));

        using var response = await harness.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        var stored = await dbContext.Set<ServiceRequest>().SingleAsync(CancellationToken.None);
        Assert.Equal(ServiceSeedData.SoftwareEngineeringId, stored.ServiceId);
        Assert.Equal(DepartmentSeedData.ItSolutionsId, stored.DepartmentId);
    }

    [Fact]
    public async Task Department_with_service_from_other_department_rejected_without_blob_or_db_write()
    {
        await using var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(_fixture.ConnectionString);
        var idempotencyKey = TestIdempotencyKey(4);
        using var request = SubmissionTestSupport.CreateServiceRequestMessage(
            idempotencyKey,
            SubmissionTestSupport.BaseServiceScalars(
                DepartmentSeedData.ItSolutionsSlug,
                ServiceSeedData.DigitalGrowthAndCampaignsSlug));

        using var response = await harness.Client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        using var document = JsonDocument.Parse(body);
        Assert.Equal("ASQ-SELECTION-STALE", document.RootElement.GetProperty("errorCode").GetString());

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        Assert.Equal(0, await dbContext.Set<ServiceRequest>().CountAsync(CancellationToken.None));
        Assert.Equal(0, harness.BlobSpy.StageCount);
    }

    [Fact]
    public async Task Unknown_department_rejected()
    {
        await using var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(_fixture.ConnectionString);
        using var request = SubmissionTestSupport.CreateServiceRequestMessage(
            TestIdempotencyKey(5),
            SubmissionTestSupport.BaseServiceScalars("unknown-department"));

        using var response = await harness.Client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        using var document = JsonDocument.Parse(body);
        Assert.Equal("ASQ-SELECTION-STALE", document.RootElement.GetProperty("errorCode").GetString());
    }

    [Fact]
    public async Task Unknown_service_rejected()
    {
        await using var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(_fixture.ConnectionString);
        using var request = SubmissionTestSupport.CreateServiceRequestMessage(
            TestIdempotencyKey(6),
            SubmissionTestSupport.BaseServiceScalars(
                DepartmentSeedData.ItSolutionsSlug,
                "unknown-service-slug"));

        using var response = await harness.Client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        using var document = JsonDocument.Parse(body);
        Assert.Equal("ASQ-SELECTION-STALE", document.RootElement.GetProperty("errorCode").GetString());
    }

    [Fact]
    public async Task Omitted_service_and_supplied_service_produce_distinct_fingerprints_and_idempotency_conflict()
    {
        await using var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(_fixture.ConnectionString);
        var idempotencyKey = TestIdempotencyKey(7);

        using (var first = SubmissionTestSupport.CreateServiceRequestMessage(
                   idempotencyKey,
                   SubmissionTestSupport.BaseServiceScalars(DepartmentSeedData.ItSolutionsSlug)))
        {
            using var firstResponse = await harness.Client.SendAsync(first);
            Assert.Equal(HttpStatusCode.Created, firstResponse.StatusCode);
        }

        using (var second = SubmissionTestSupport.CreateServiceRequestMessage(
                   idempotencyKey,
                   SubmissionTestSupport.BaseServiceScalars(
                       DepartmentSeedData.ItSolutionsSlug,
                       ServiceSeedData.SoftwareEngineeringSlug)))
        {
            using var secondResponse = await harness.Client.SendAsync(second);
            var body = await secondResponse.Content.ReadAsStringAsync();
            Assert.Equal(HttpStatusCode.Conflict, secondResponse.StatusCode);
            using var document = JsonDocument.Parse(body);
            Assert.Equal("ASQ-IDEMPOTENCY-CONFLICT", document.RootElement.GetProperty("errorCode").GetString());
        }

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        Assert.Equal(1, await dbContext.Set<ServiceRequest>().CountAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Whitespace_service_slug_behaves_like_omitted_service()
    {
        await using var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(_fixture.ConnectionString);
        var idempotencyKey = TestIdempotencyKey(8);
        using var request = SubmissionTestSupport.CreateServiceRequestMessage(
            idempotencyKey,
            SubmissionTestSupport.BaseServiceScalars(DepartmentSeedData.ItSolutionsSlug, "   "));

        using var response = await harness.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        var stored = await dbContext.Set<ServiceRequest>().SingleAsync(CancellationToken.None);
        Assert.Null(stored.ServiceId);
    }

    [Fact]
    public async Task Same_idempotency_key_and_same_payload_replays_original_201()
    {
        await using var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(_fixture.ConnectionString);
        var idempotencyKey = TestIdempotencyKey(9);
        var scalars = SubmissionTestSupport.BaseServiceScalars(DepartmentSeedData.ItSolutionsSlug);

        using var first = SubmissionTestSupport.CreateServiceRequestMessage(idempotencyKey, scalars);
        using var firstResponse = await harness.Client.SendAsync(first);
        var firstBody = await firstResponse.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.Created, firstResponse.StatusCode);

        using var second = SubmissionTestSupport.CreateServiceRequestMessage(idempotencyKey, scalars);
        using var secondResponse = await harness.Client.SendAsync(second);
        Assert.Equal(HttpStatusCode.Created, secondResponse.StatusCode);

        using var firstDocument = JsonDocument.Parse(firstBody);
        using var secondDocument = JsonDocument.Parse(await secondResponse.Content.ReadAsStringAsync());
        Assert.Equal(
            firstDocument.RootElement.GetProperty("referenceCode").GetString(),
            secondDocument.RootElement.GetProperty("referenceCode").GetString());

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        Assert.Equal(1, await dbContext.Set<ServiceRequest>().CountAsync(CancellationToken.None));
    }

    private static void AssertNoStore(CacheControlHeaderValue? cacheControl)
    {
        Assert.NotNull(cacheControl);
        Assert.True(cacheControl!.NoStore);
    }
}
