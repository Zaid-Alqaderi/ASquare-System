using System.Net;
using System.Text.Json;
using A.Square.PublicApi.Modules.Submissions.Application;
using A.Square.PublicApi.Modules.Submissions.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;

namespace A.Square.PublicApi.FunctionalTests;

public sealed class SubmissionReadinessMatrixFunctionalTests
{
    private const string UnusedConnectionString =
        "Host=127.0.0.1;Port=1;Database=functional_isolation;Username=x;Password=y;Timeout=1;Command Timeout=1;Pooling=false";

    public static IEnumerable<object[]> MissingLaunchCriticalSettings =>
        new List<object[]>
        {
            new object[] { new Dictionary<string, string?> { ["Submissions:PrivacyPolicyVersion"] = "not-a-published-version" } },
            new object[] { new Dictionary<string, string?> { ["Submissions:Turnstile:Secret"] = "" } },
            new object[] { new Dictionary<string, string?> { ["Submissions:Turnstile:SiteverifyUri"] = "http://insecure.test/verify" } },
            new object[] { new Dictionary<string, string?> { ["Submissions:Blob:ContainerName"] = "wrong-container" } },
            new object[] { new Dictionary<string, string?> { ["Submissions:RateLimiting:PartitionPepper"] = "" } },
            new object[] { new Dictionary<string, string?> { ["Submissions:RateLimiting:UploadConcurrency:QueueLimit"] = "1" } },
            new object[] { new Dictionary<string, string?> { ["Submissions:Multipart:CareerOverheadBytes"] = "0" } },
            new object[] { new Dictionary<string, string?> { ["Submissions:Reconciliation:MinimumOrphanAgeSeconds"] = "1" } },
        };

    [Theory]
    [MemberData(nameof(MissingLaunchCriticalSettings))]
    public async Task Missing_or_malformed_launch_setting_fails_closed(Dictionary<string, string?> overrides)
    {
        await using var factory = new SubmissionReadinessMatrixFactory(overrides);
        using var client = factory.CreateClient(
            new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

        using var settings = await client.GetAsync("/api/v1/submission-settings");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, settings.StatusCode);

        using var request = CreateDisabledPost("/api/v1/service-requests");
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [Fact]
    public async Task Enabled_switches_without_launch_capabilities_remain_disabled()
    {
        var overrides = new Dictionary<string, string?>(SubmissionReadinessMatrixFactory.EnabledBaseline)
        {
            ["Submissions:CareerApplications:Enabled"] = "true",
            ["Submissions:ServiceRequests:Enabled"] = "true",
        };
        await using var factory = new SubmissionReadinessMatrixFactory(overrides, overrideLaunchCapabilities: false);
        using var client = factory.CreateClient(
            new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        using var settings = await client.GetAsync("/api/v1/submission-settings");
        var body = await settings.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, settings.StatusCode);
        using var document = JsonDocument.Parse(body);
        Assert.False(document.RootElement.GetProperty("careerApplications").GetProperty("enabled").GetBoolean());
        Assert.False(document.RootElement.GetProperty("serviceRequests").GetProperty("enabled").GetBoolean());

        using var post = CreateDisabledPost("/api/v1/service-requests");
        using var response = await client.SendAsync(post);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [Fact]
    public async Task Production_environment_rejects_development_blob_emulator_override()
    {
        var overrides = new Dictionary<string, string?>(SubmissionReadinessMatrixFactory.EnabledBaseline)
        {
            ["Submissions:Blob:UseDevelopmentEmulator"] = "true",
        };
        await using var factory = new SubmissionReadinessMatrixFactory(
            overrides,
            environmentName: Environments.Production);
        using var client = factory.CreateClient(
            new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        using var settings = await client.GetAsync("/api/v1/submission-settings");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, settings.StatusCode);
    }

    private static HttpRequestMessage CreateDisabledPost(string path)
    {
        var content = new MultipartFormDataContent();
        content.Add(new StringContent("ignored"), "requesterName");
        var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = content };
        request.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        request.Headers.TryAddWithoutValidation("X-ASQ-Turnstile-Token", "token");
        return request;
    }

    private sealed class SubmissionReadinessMatrixFactory : WebApplicationFactory<Program>
    {
        internal static readonly Dictionary<string, string?> EnabledBaseline =
            new(StringComparer.Ordinal)
            {
                ["Submissions:CareerApplications:Enabled"] = "true",
                ["Submissions:ServiceRequests:Enabled"] = "true",
                ["Submissions:PrivacyPolicyVersion"] = "privacy-2026-08-01-v1",
                ["Submissions:StaffNotificationRecipient"] = "staff@asquare.test",
                ["Submissions:Turnstile:Secret"] = "test-secret",
                ["Submissions:Turnstile:TimeoutSeconds"] = "5",
                ["Submissions:Turnstile:SiteverifyUri"] = "https://challenges.cloudflare.com/turnstile/v0/siteverify",
                ["Submissions:Blob:ServiceUri"] = "https://127.0.0.1:10000/devstoreaccount1",
                ["Submissions:Blob:ContainerName"] = AzureQuarantineBlobStorage.ContainerName,
                ["Submissions:Blob:UseDevelopmentEmulator"] = "true",
                ["Submissions:RateLimiting:PartitionPepper"] = "test-pepper",
                ["Submissions:RateLimiting:Global:PermitLimit"] = "100",
                ["Submissions:RateLimiting:Global:WindowSeconds"] = "60",
                ["Submissions:RateLimiting:CareerApplications:PermitLimit"] = "100",
                ["Submissions:RateLimiting:CareerApplications:WindowSeconds"] = "60",
                ["Submissions:RateLimiting:ServiceRequests:PermitLimit"] = "100",
                ["Submissions:RateLimiting:ServiceRequests:WindowSeconds"] = "60",
                ["Submissions:RateLimiting:UploadConcurrency:PermitLimit"] = "10",
                ["Submissions:RateLimiting:UploadConcurrency:QueueLimit"] = "0",
                ["Submissions:Multipart:CareerOverheadBytes"] = "65536",
                ["Submissions:Multipart:ServiceOverheadBytes"] = "65536",
                ["Submissions:Turnstile:ExpectedHostnames:0"] = "localhost",
                ["Submissions:Reconciliation:MinimumOrphanAgeSeconds"] = "1800",
            };

        private readonly Dictionary<string, string?> _overrides;
        private readonly bool _overrideLaunchCapabilities;
        private readonly string _environmentName;

        public SubmissionReadinessMatrixFactory(
            Dictionary<string, string?> overrides,
            bool overrideLaunchCapabilities = true,
            string environmentName = "Development")
        {
            _overrides = overrides;
            _overrideLaunchCapabilities = overrideLaunchCapabilities;
            _environmentName = environmentName;
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment(_environmentName);
            builder.UseSetting("ConnectionStrings:PublicWebsite", UnusedConnectionString);
            builder.ConfigureAppConfiguration((_, config) =>
            {
                var settings = new Dictionary<string, string?>(EnabledBaseline);
                foreach (var (key, value) in _overrides)
                {
                    settings[key] = value;
                }

                settings["ConnectionStrings:PublicWebsite"] = UnusedConnectionString;
                config.AddInMemoryCollection(settings);
            });

            builder.ConfigureTestServices(services =>
            {
                services.PostConfigure<HealthCheckServiceOptions>(options =>
                {
                    foreach (var registration in options.Registrations
                                 .Where(registration => registration.Name == "postgresql")
                                 .ToList())
                    {
                        options.Registrations.Remove(registration);
                    }
                });

                if (_overrideLaunchCapabilities)
                {
                    services.AddSingleton<ISubmissionLaunchCapabilities, TestLaunchCapabilities>();
                }

                if (!string.Equals(_environmentName, Environments.Production, StringComparison.Ordinal))
                {
                    services.RemoveAll<IQuarantineBlobReadiness>();
                    services.AddSingleton<IQuarantineBlobReadiness>(provider =>
                        new AlwaysVerifiedQuarantineBlobReadiness(
                            provider.GetRequiredService<IHostEnvironment>()));
                }
            });
        }

        private sealed class TestLaunchCapabilities : ISubmissionLaunchCapabilities
        {
            public bool ScanResultProcessingIsReady => true;
            public bool ReceiptDeliveryIsReady => true;
            public bool InternalInboxIsReady => true;
            public bool MalwareScanningOperationsAreReady => true;
            public bool CostSuitabilityIsApproved => true;
            public bool PrivacyNoticeIsPublished => true;
        }
    }
}
