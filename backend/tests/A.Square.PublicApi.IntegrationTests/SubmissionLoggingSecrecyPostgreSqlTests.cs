using System.Net;
using System.Text.Json;
using A.Square.PublicApi.Modules.Submissions.Application;

namespace A.Square.PublicApi.IntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class SubmissionLoggingSecrecyPostgreSqlTests
{
    private const string CareerSlug = "wp13-logging-career";
    private readonly PostgreSqlFixture _fixture;

    public SubmissionLoggingSecrecyPostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Acceptance_path_logs_and_responses_exclude_sentinel_values()
    {
        // Boundary: this test asserts public HTTP responses and captured app logs only.
        // It does not inspect provider-side telemetry, database row contents, or blob metadata.
        await using var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(
            _fixture.ConnectionString,
            new SubmissionTestHostOptions
            {
                ExtraConfiguration = new Dictionary<string, string?>
                {
                    ["Submissions:Turnstile:Secret"] = SubmissionTestSupport.SentinelValues.TurnstileSecret,
                    ["Submissions:StaffNotificationRecipient"] = SubmissionTestSupport.SentinelValues.StaffRecipient,
                    ["Submissions:RateLimiting:PartitionPepper"] = SubmissionTestSupport.SentinelValues.PartitionPepper,
                },
            });
        await SubmissionTestSupport.SeedOpportunityAsync(harness.Factory.Services, CareerSlug);
        var scalars = SubmissionTestSupport.BaseCareerScalars();
        scalars[SubmissionFieldNames.Email] = SubmissionTestSupport.SentinelValues.ApplicantEmail;
        using var request = SubmissionTestSupport.CreateCareerApplicationMessage(
            CareerSlug,
            Guid.NewGuid(),
            scalars);
        using var response = await harness.Client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        AssertNoSentinels(body);
        foreach (var message in harness.LogCapture.Messages)
        {
            AssertNoSentinels(message);
        }

        Assert.NotEmpty(harness.BlobSpy.StageEvidence);
        foreach (var evidence in harness.BlobSpy.StageEvidence)
        {
            AssertNoSentinels(evidence.ContentType);
            AssertNoSentinels(evidence.Kind);
            AssertNoSentinels(evidence.CorrelationId);
            AssertNoSentinels(evidence.Sha256Hex);
            Assert.DoesNotContain(
                SubmissionTestSupport.SentinelValues.ApplicantEmail,
                evidence.CorrelationId,
                StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("cv.pdf", evidence.Kind, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("cv.pdf", evidence.CorrelationId, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("@", evidence.CorrelationId, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Validation_failure_excludes_sentinels_from_problem_response()
    {
        await using var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(
            _fixture.ConnectionString,
            new SubmissionTestHostOptions
            {
                ExtraConfiguration = new Dictionary<string, string?>
                {
                    ["Submissions:Turnstile:Secret"] = SubmissionTestSupport.SentinelValues.TurnstileSecret,
                },
            });
        await SubmissionTestSupport.SeedOpportunityAsync(harness.Factory.Services, CareerSlug);
        harness.TurnstileSpy.Fail = true;
        using var request = SubmissionTestSupport.CreateCareerApplicationMessage(
            CareerSlug,
            Guid.NewGuid(),
            SubmissionTestSupport.BaseCareerScalars());
        using var response = await harness.Client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        AssertNoSentinels(body);
        foreach (var message in harness.LogCapture.Messages)
        {
            AssertNoSentinels(message);
        }
    }

    private static void AssertNoSentinels(string value)
    {
        Assert.DoesNotContain(SubmissionTestSupport.SentinelValues.TurnstileSecret, value, StringComparison.Ordinal);
        Assert.DoesNotContain(SubmissionTestSupport.SentinelValues.StaffRecipient, value, StringComparison.Ordinal);
        Assert.DoesNotContain(SubmissionTestSupport.SentinelValues.PartitionPepper, value, StringComparison.Ordinal);
        Assert.DoesNotContain(SubmissionTestSupport.SentinelValues.ApplicantEmail, value, StringComparison.Ordinal);
        Assert.DoesNotContain(SubmissionTestSupport.TurnstileToken, value, StringComparison.Ordinal);
    }
}
