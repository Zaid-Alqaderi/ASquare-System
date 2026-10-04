using A.Square.InternalSystem.Persistence;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;

namespace A.Square.InternalSystem.Host.Configuration;

internal static class HealthCheckEndpointExtensions
{
    public static void MapApplicationHealthChecks(this WebApplication app)
    {
        app.MapHealthChecks("/health/live", new HealthCheckOptions
        {
            Predicate = _ => false,
        }).AllowAnonymous();

        app.MapHealthChecks("/health/ready", new HealthCheckOptions
        {
            Predicate = check =>
                check.Tags.Contains(InternalPersistenceExtensions.ReadyHealthCheckTag),
        }).AllowAnonymous();
    }
}
