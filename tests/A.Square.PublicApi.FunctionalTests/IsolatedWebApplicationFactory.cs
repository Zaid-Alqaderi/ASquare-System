using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace A.Square.PublicApi.FunctionalTests;

/// <summary>
/// Isolates infrastructure-only functional tests from the production PostgreSQL ready check
/// without changing production registration.
/// </summary>
public sealed class IsolatedWebApplicationFactory : WebApplicationFactory<Program>
{
    // Satisfies AddPersistence configuration requirements only. The postgresql ready check
    // is removed below so these tests never open a real database connection.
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
