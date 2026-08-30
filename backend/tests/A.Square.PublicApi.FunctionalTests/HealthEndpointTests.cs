using System.Net;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;

namespace A.Square.PublicApi.FunctionalTests;

public sealed class HealthEndpointTests : IClassFixture<IsolatedWebApplicationFactory>
{
    private const string ReadyCheckName = "test-ready-dependency";
    private const string UntaggedCheckName = "test-untagged-dependency";
    private const string ReadyDiagnostic = "test readiness diagnostic must remain private";
    private const string UntaggedDiagnostic = "test dependency diagnostic must remain private";

    private readonly IsolatedWebApplicationFactory _factory;
    private readonly HttpClient _client;

    public HealthEndpointTests(IsolatedWebApplicationFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
            });
    }

    [Fact]
    public async Task Live_returns_healthy_plaintext()
    {
        using var response = await _client.GetAsync("/health/live");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        AssertPlaintextHealthy(response.Content.Headers.ContentType);

        var body = (await response.Content.ReadAsStringAsync()).Trim();
        Assert.Equal("Healthy", body);
    }

    [Fact]
    public async Task Ready_returns_healthy_when_no_ready_checks_are_registered()
    {
        using var response = await _client.GetAsync("/health/ready");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        AssertPlaintextHealthy(response.Content.Headers.ContentType);

        var body = (await response.Content.ReadAsStringAsync()).Trim();
        Assert.Equal("Healthy", body);
    }

    [Fact]
    public async Task Ready_returns_unhealthy_without_exposing_failing_check_details()
    {
        using var factory = CreateFactoryWithFailingChecks(includeReadyCheck: true);
        using var client = CreateHttpsClient(factory);

        using var response = await client.GetAsync("/health/ready");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        AssertPlaintextHealthy(response.Content.Headers.ContentType);

        var body = (await response.Content.ReadAsStringAsync()).Trim();
        Assert.Equal("Unhealthy", body);
        AssertProbeBodyIsSafe(body);
    }

    [Fact]
    public async Task Live_ignores_readiness_and_dependency_failures()
    {
        using var factory = CreateFactoryWithFailingChecks(includeReadyCheck: true);
        using var client = CreateHttpsClient(factory);

        using var response = await client.GetAsync("/health/live");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        AssertPlaintextHealthy(response.Content.Headers.ContentType);

        var body = (await response.Content.ReadAsStringAsync()).Trim();
        Assert.Equal("Healthy", body);
        AssertProbeBodyIsSafe(body);
    }

    [Fact]
    public async Task Ready_ignores_untagged_dependency_failure()
    {
        using var factory = CreateFactoryWithFailingChecks(includeReadyCheck: false);
        using var client = CreateHttpsClient(factory);

        using var response = await client.GetAsync("/health/ready");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        AssertPlaintextHealthy(response.Content.Headers.ContentType);

        var body = (await response.Content.ReadAsStringAsync()).Trim();
        Assert.Equal("Healthy", body);
        AssertProbeBodyIsSafe(body);
    }

    private WebApplicationFactory<Program> CreateFactoryWithFailingChecks(bool includeReadyCheck)
    {
        return _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureLogging(logging => logging.ClearProviders());
            builder.ConfigureTestServices(services =>
            {
                var healthChecks = services
                    .AddHealthChecks()
                    .AddCheck(
                        UntaggedCheckName,
                        () => HealthCheckResult.Unhealthy(
                            UntaggedDiagnostic,
                            new InvalidOperationException(UntaggedDiagnostic)));

                if (includeReadyCheck)
                {
                    healthChecks.AddCheck(
                        ReadyCheckName,
                        () => HealthCheckResult.Unhealthy(
                            ReadyDiagnostic,
                            new InvalidOperationException(ReadyDiagnostic)),
                        tags: ["ready"]);
                }
            });
        });
    }

    private static HttpClient CreateHttpsClient(WebApplicationFactory<Program> factory)
    {
        return factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
            });
    }

    private static void AssertProbeBodyIsSafe(string body)
    {
        Assert.False(body.Contains(ReadyCheckName, StringComparison.Ordinal));
        Assert.False(body.Contains(UntaggedCheckName, StringComparison.Ordinal));
        Assert.False(body.Contains(ReadyDiagnostic, StringComparison.Ordinal));
        Assert.False(body.Contains(UntaggedDiagnostic, StringComparison.Ordinal));
        Assert.False(body.Contains(nameof(InvalidOperationException), StringComparison.Ordinal));
    }

    private static void AssertPlaintextHealthy(MediaTypeHeaderValue? contentType)
    {
        Assert.NotNull(contentType);
        Assert.Equal("text/plain", contentType.MediaType);
    }
}
