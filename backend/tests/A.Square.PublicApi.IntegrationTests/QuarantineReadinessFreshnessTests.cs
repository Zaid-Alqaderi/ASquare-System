using System.Net;
using A.Square.PublicApi.Modules.Submissions.Application;
using A.Square.PublicApi.Modules.Submissions.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace A.Square.PublicApi.IntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class QuarantineReadinessFreshnessTests
{
    private const string CareerSlug = "wp13-readiness-freshness";
    private readonly PostgreSqlFixture _fixture;

    public QuarantineReadinessFreshnessTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public void Readiness_fails_closed_before_first_probe_and_after_expiry()
    {
        var time = new MutableTimeProvider(new DateTimeOffset(2026, 8, 22, 0, 0, 0, TimeSpan.Zero));
        var options = Options.Create(
            new SubmissionsOptions
            {
                Blob =
                {
                    ServiceUri = "https://example.blob.core.windows.net",
                    ContainerName = AzureQuarantineBlobStorage.ContainerName,
                    UseDevelopmentEmulator = true,
                    ReadinessFreshnessSeconds = 180,
                },
            });
        var environment = new ReadinessHostEnvironment();
        var readiness = new QuarantineBlobContainerReadiness(time, options, environment);

        Assert.False(readiness.IsPrivateContainerVerified);

        readiness.RecordSuccessfulProbe(BlobProviderConfiguration.Identity(options.Value));
        Assert.True(readiness.IsPrivateContainerVerified);

        time.Advance(TimeSpan.FromSeconds(181));
        Assert.False(readiness.IsPrivateContainerVerified);

        readiness.Clear();
        Assert.False(readiness.IsPrivateContainerVerified);
    }

    [Fact]
    public void Failed_probe_and_identity_change_clear_readiness()
    {
        var time = new MutableTimeProvider(DateTimeOffset.UtcNow);
        var options = Options.Create(
            new SubmissionsOptions
            {
                Blob =
                {
                    ServiceUri = "https://example.blob.core.windows.net",
                    ContainerName = AzureQuarantineBlobStorage.ContainerName,
                    UseDevelopmentEmulator = true,
                    ReadinessFreshnessSeconds = 180,
                },
            });
        var readiness = new QuarantineBlobContainerReadiness(time, options, new ReadinessHostEnvironment());
        readiness.RecordSuccessfulProbe(BlobProviderConfiguration.Identity(options.Value));
        Assert.True(readiness.IsPrivateContainerVerified);

        readiness.Clear();
        Assert.False(readiness.IsPrivateContainerVerified);

        readiness.RecordSuccessfulProbe("other-identity");
        Assert.False(readiness.IsPrivateContainerVerified);
    }

    [Fact]
    public async Task Settings_and_post_fail_closed_after_freshness_expiry_without_a_new_probe()
    {
        var time = new MutableTimeProvider(DateTimeOffset.UtcNow);
        await using var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(
            _fixture.ConnectionString,
            new SubmissionTestHostOptions
            {
                UseAlwaysVerifiedBlobReadiness = false,
                TimeProvider = time,
                ExtraConfiguration = new Dictionary<string, string?>
                {
                    ["Submissions:Blob:ReadinessFreshnessSeconds"] = "180",
                    ["Submissions:Reconciliation:QuarantineIntervalSeconds"] = "86400",
                },
            });
        await SubmissionTestSupport.SeedOpportunityAsync(harness.Factory.Services, CareerSlug);

        var readiness = harness.Factory.Services.GetRequiredService<QuarantineBlobContainerReadiness>();
        var hosted = harness.Factory.Services
            .GetServices<IHostedService>()
            .OfType<QuarantineBlobContainerReadinessHostedService>()
            .Single();
        await hosted.ProbeOnceAsync(CancellationToken.None);
        Assert.True(readiness.IsPrivateContainerVerified);

        using (var settings = await harness.Client.GetAsync("/api/v1/submission-settings"))
        {
            Assert.Equal(HttpStatusCode.OK, settings.StatusCode);
            var body = await settings.Content.ReadAsStringAsync();
            Assert.Contains("\"enabled\":true", body, StringComparison.Ordinal);
        }

        time.Advance(TimeSpan.FromSeconds(181));
        Assert.False(readiness.IsPrivateContainerVerified);

        using (var settings = await harness.Client.GetAsync("/api/v1/submission-settings"))
        {
            Assert.Equal(HttpStatusCode.OK, settings.StatusCode);
            var body = await settings.Content.ReadAsStringAsync();
            Assert.Contains("\"enabled\":false", body, StringComparison.Ordinal);
        }

        using var request = SubmissionTestSupport.CreateCareerApplicationMessage(
            CareerSlug,
            Guid.NewGuid(),
            SubmissionTestSupport.BaseCareerScalars());
        using var response = await harness.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    private sealed class ReadinessHostEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;

        public string ApplicationName { get; set; } = "tests";

        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;

        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } =
            new Microsoft.Extensions.FileProviders.NullFileProvider();
    }
}
