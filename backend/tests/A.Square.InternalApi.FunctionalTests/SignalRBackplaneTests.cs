using A.Square.InternalApi.Host;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.InternalApi.FunctionalTests;

public sealed class SignalRBackplaneTests
{
    [Fact]
    public void Required_backplane_without_provider_fails_startup_gate()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["SignalR:Required"] = "true",
            })
            .Build();
        var services = new ServiceCollection();
        services.AddConfiguredSignalRBackplane(configuration);
        using var provider = services.BuildServiceProvider();

        Assert.Throws<InvalidOperationException>(() =>
            SignalRBackplaneConfigurationGuard.ThrowIfRequired(provider));
    }

    [Fact]
    public void Configured_redis_provider_satisfies_startup_gate_without_connecting_here()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["SignalR:Required"] = "true",
                ["SignalR:Provider"] = "Redis",
                ["SignalR:ConnectionString"] = "localhost:6379",
            })
            .Build();
        var services = new ServiceCollection();
        services.AddConfiguredSignalRBackplane(configuration);
        using var provider = services.BuildServiceProvider();

        SignalRBackplaneConfigurationGuard.ThrowIfRequired(provider);
    }
}
