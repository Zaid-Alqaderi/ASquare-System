using Microsoft.AspNetCore.Mvc.Testing;

namespace A.Square.PublicApi.FunctionalTests;

[CollectionDefinition(CollectionName, DisableParallelization = true)]
public sealed class ForwardedHeadersHostSwitchCollection
{
    public const string CollectionName = "Forwarded-header host-switch environment";
}

[Collection(ForwardedHeadersHostSwitchCollection.CollectionName)]
public sealed class ForwardedHeadersHostSwitchTests
{
    private const string HostSwitchName = "ASPNETCORE_FORWARDEDHEADERS_ENABLED";

    [Theory]
    [InlineData("true")]
    [InlineData("TRUE")]
    [InlineData(" \ttrue\r\n")]
    public async Task Enabling_framework_host_switch_prevents_host_startup(string value)
    {
        using var environment = new ProcessEnvironmentVariableScope(HostSwitchName, value);
        using var factory = new IsolatedWebApplicationFactory();

        var exception = await Assert.ThrowsAnyAsync<Exception>(async () =>
        {
            using var client = CreateHttpClient(factory);
            using var response = await client.GetAsync("/health/live");
        });

        var startupFailure = exception.ToString();
        Assert.Contains(HostSwitchName, startupFailure, StringComparison.Ordinal);
        Assert.Contains("is prohibited", startupFailure, StringComparison.Ordinal);
        Assert.Contains("bypasses the application's explicit trusted-proxy policy", startupFailure, StringComparison.Ordinal);
        Assert.Contains("Remove or disable", startupFailure, StringComparison.Ordinal);
        Assert.Contains("ForwardedHeaders:KnownProxies", startupFailure, StringComparison.Ordinal);
        Assert.Contains("ForwardedHeaders:KnownNetworks", startupFailure, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Disabled_framework_host_switch_does_not_block_host_startup()
    {
        using var environment = new ProcessEnvironmentVariableScope(HostSwitchName, "false");

        await AssertHostStarts();
    }

    [Fact]
    public async Task Unset_framework_host_switch_does_not_block_host_startup()
    {
        using var environment = new ProcessEnvironmentVariableScope(HostSwitchName, null);

        await AssertHostStarts();
    }

    private static async Task AssertHostStarts()
    {
        using var factory = new IsolatedWebApplicationFactory();
        using var client = CreateHttpClient(factory);
        using var response = await client.GetAsync("/health/live");

        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
    }

    private static HttpClient CreateHttpClient(WebApplicationFactory<Program> factory) =>
        factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = false,
                BaseAddress = new Uri("https://api.example.test"),
            });

    private sealed class ProcessEnvironmentVariableScope : IDisposable
    {
        private readonly string _name;
        private readonly string? _originalValue;
        private bool _disposed;

        public ProcessEnvironmentVariableScope(string name, string? value)
        {
            _name = name;
            _originalValue = Environment.GetEnvironmentVariable(name, EnvironmentVariableTarget.Process);
            Environment.SetEnvironmentVariable(name, value, EnvironmentVariableTarget.Process);
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            Environment.SetEnvironmentVariable(
                _name,
                _originalValue,
                EnvironmentVariableTarget.Process);
            _disposed = true;
        }
    }
}
