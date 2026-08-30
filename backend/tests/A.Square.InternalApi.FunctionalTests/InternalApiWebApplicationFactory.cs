using A.Square.InternalApi.Host;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace A.Square.InternalApi.FunctionalTests;

public sealed class InternalApiWebApplicationFactory : WebApplicationFactory<InternalApiAssemblyMarker>
{
    private const string UnusedConnectionString =
        "Host=127.0.0.1;Port=1;Database=internal_functional_isolation;Username=x;Password=y;Timeout=1;Command Timeout=1;Pooling=false";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:PublicWebsite", UnusedConnectionString);
        builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["ConnectionStrings:PublicWebsite"] = UnusedConnectionString,
            }));

        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IInternalAuthenticationAdapter, TestInternalAuthenticationAdapter>();
            services.AddAuthentication(options =>
                {
                    options.DefaultAuthenticateScheme = TestInternalAuthenticationHandler.SchemeName;
                    options.DefaultChallengeScheme = TestInternalAuthenticationHandler.SchemeName;
                })
                .AddScheme<AuthenticationSchemeOptions, TestInternalAuthenticationHandler>(
                    TestInternalAuthenticationHandler.SchemeName,
                    _ => { });
            services.AddControllers().AddApplicationPart(typeof(Wp1ProbeController).Assembly);
            services.PostConfigure<HealthCheckServiceOptions>(options =>
            {
                foreach (var registration in options.Registrations
                             .Where(registration => registration.Tags.Contains("ready"))
                             .ToArray())
                {
                    options.Registrations.Remove(registration);
                }
            });
        });
    }
}
