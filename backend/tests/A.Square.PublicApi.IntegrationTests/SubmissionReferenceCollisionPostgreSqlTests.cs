using System.Text.Json;
using A.Square.PublicApi.Modules.Careers.Domain;
using A.Square.PublicApi.Modules.Departments.Infrastructure;
using A.Square.PublicApi.Modules.Submissions.Application;
using A.Square.PublicApi.Modules.Submissions.Domain;
using A.Square.PublicApi.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.PublicApi.IntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class SubmissionReferenceCollisionPostgreSqlTests
{
    private const string OpenSlug = "wp13-reference-collision";
    private readonly PostgreSqlFixture _fixture;

    public SubmissionReferenceCollisionPostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Persisted_outbox_payloads_contain_only_final_unique_reference_code()
    {
        const string colliding = "ASQ-AAAA-AAAA-AAAA-AAA1";
        const string unique = "ASQ-BBBB-BBBB-BBBB-BBB2";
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
        Assert.Equal(System.Net.HttpStatusCode.Created, response.StatusCode);
        using var document = JsonDocument.Parse(body);
        Assert.Equal(unique, document.RootElement.GetProperty("referenceCode").GetString());

        await using (var scope = harness.Factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
            var outbox = await db.Set<NotificationOutbox>().ToListAsync(CancellationToken.None);
            Assert.NotEmpty(outbox);
            foreach (var row in outbox)
            {
                using var payload = JsonDocument.Parse(row.PayloadJson);
                var referenceCode = payload.RootElement.GetProperty("referenceCode").GetString();
                Assert.False(string.IsNullOrWhiteSpace(referenceCode));
                Assert.DoesNotContain(colliding, row.PayloadJson, StringComparison.Ordinal);
                Assert.Contains(unique, row.PayloadJson, StringComparison.Ordinal);
            }
        }
    }

    [Fact]
    public async Task Service_request_outbox_payloads_contain_only_final_unique_reference_code()
    {
        const string colliding = "ASQ-SSSS-SSSS-SSSS-SSS1";
        const string unique = "ASQ-TTTT-TTTT-TTTT-TTT2";
        var generator = new QueuedReferenceCodeGenerator(colliding, unique);
        await using var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(
            _fixture.ConnectionString,
            new SubmissionTestHostOptions { ReferenceCodes = generator });

        await using (var scope = harness.Factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
            db.Set<ServiceRequest>().Add(
                new ServiceRequest
                {
                    Id = Guid.NewGuid(),
                    ReferenceCode = colliding,
                    IdempotencyKey = Guid.NewGuid(),
                    RequestFingerprint = new string('d', 64),
                    DepartmentId = DepartmentSeedData.ItSolutionsId,
                    ServiceId = null,
                    RequesterName = "Existing",
                    Email = "existing-sr@example.com",
                    RequestTitle = "Existing title",
                    DetailedDescription = "Existing detailed description for collision seed.",
                    SecurityStatus = SubmissionSecurityStatuses.PendingScan,
                    PrivacyConsentAt = DateTimeOffset.UtcNow,
                    PrivacyPolicyVersion = SubmissionTestSupport.PrivacyVersion,
                    CreatedAt = DateTimeOffset.UtcNow,
                });
            await db.SaveChangesAsync(CancellationToken.None);
        }

        using var request = SubmissionTestSupport.CreateServiceRequestMessage(
            Guid.NewGuid(),
            SubmissionTestSupport.BaseServiceScalars(DepartmentSeedData.ItSolutionsSlug));
        using var response = await harness.Client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Equal(System.Net.HttpStatusCode.Created, response.StatusCode);
        using var document = JsonDocument.Parse(body);
        Assert.Equal(unique, document.RootElement.GetProperty("referenceCode").GetString());

        await using (var scope = harness.Factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
            var outbox = await db.Set<NotificationOutbox>().ToListAsync(CancellationToken.None);
            Assert.NotEmpty(outbox);
            foreach (var row in outbox)
            {
                Assert.DoesNotContain(colliding, row.PayloadJson, StringComparison.Ordinal);
                Assert.Contains(unique, row.PayloadJson, StringComparison.Ordinal);
            }
        }
    }
}
