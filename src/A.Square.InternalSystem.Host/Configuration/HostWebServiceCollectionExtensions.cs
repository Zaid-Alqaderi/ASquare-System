using A.Square.InternalSystem.Identity.Api;

namespace A.Square.InternalSystem.Host.Configuration;

internal static class HostWebServiceCollectionExtensions
{
    public static IServiceCollection AddInternalFrontendCors(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);

        services.AddCors(options =>
        {
            options.AddDefaultPolicy(policy =>
                policy.WithOrigins(InternalFrontendOrigins.Resolve(configuration, environment))
                    .WithMethods("GET", "POST", "OPTIONS")
                    .AllowAnyHeader()
                    .AllowCredentials());
        });

        return services;
    }

    public static IMvcBuilder AddIdentityApiControllers(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        return services.AddControllers().AddApplicationPart(typeof(IdentityApiAssemblyMarker).Assembly);
    }
}
