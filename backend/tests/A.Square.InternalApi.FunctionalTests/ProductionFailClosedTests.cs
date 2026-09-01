using A.Square.InternalApi.Host;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.InternalApi.FunctionalTests;

public sealed class ProductionFailClosedTests
{
    [Fact]
    public void Production_startup_without_authentication_adapter_fails_closed()
    {
        using var factory = new MissingAuthenticationFactory();
        var exception = Assert.ThrowsAny<Exception>(() => factory.CreateClient());
        Assert.Contains(
            "requires exactly one configured authentication adapter",
            exception.ToString(),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Production_startup_with_unknown_authentication_scheme_fails_closed()
    {
        using var factory = new MissingSchemeFactory();
        var exception = Assert.ThrowsAny<Exception>(() => factory.CreateClient());
        Assert.Contains(
            "references an unregistered scheme",
            exception.ToString(),
            StringComparison.Ordinal);
    }

    private sealed class MissingAuthenticationFactory : WebApplicationFactory<InternalApiAssemblyMarker>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Production");
        }
    }


    private sealed class MissingSchemeFactory : WebApplicationFactory<InternalApiAssemblyMarker>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Production");
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<IInternalAuthenticationAdapter, TestInternalAuthenticationAdapter>();
                services.AddAuthentication(options =>
                {
                    options.DefaultAuthenticateScheme = "missing";
                    options.DefaultChallengeScheme = "missing";
                });
            });
        }
    }
}
