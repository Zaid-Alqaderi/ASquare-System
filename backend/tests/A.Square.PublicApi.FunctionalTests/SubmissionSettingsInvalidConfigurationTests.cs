using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace A.Square.PublicApi.FunctionalTests;

public sealed class SubmissionSettingsInvalidConfigurationTests : IClassFixture<InvalidSubmissionSettingsFactory>
{
    private readonly InvalidSubmissionSettingsFactory _factory;

    public SubmissionSettingsInvalidConfigurationTests(InvalidSubmissionSettingsFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Malformed_privacy_policy_version_cannot_produce_settings_representation()
    {
        using var client = _factory.CreateClient(
            new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        using var response = await client.GetAsync("/api/v1/submission-settings");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        using var document = JsonDocument.Parse(body);
        Assert.Equal("ASQ-DEPENDENCY-UNAVAILABLE", document.RootElement.GetProperty("errorCode").GetString());
    }
}

public sealed class InvalidSubmissionSettingsFactory : WebApplicationFactory<Program>
{
    private const string UnusedConnectionString =
        "Host=127.0.0.1;Port=1;Database=functional_isolation;Username=x;Password=y;Timeout=1;Command Timeout=1;Pooling=false";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:PublicWebsite", UnusedConnectionString);
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["ConnectionStrings:PublicWebsite"] = UnusedConnectionString,
                    ["Submissions:PrivacyPolicyVersion"] = "not-a-published-version",
                });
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
        });
    }
}
