using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace A.Square.InternalSystem.Host.DevelopmentIdentity;

public static class DevelopmentIdentityServiceCollectionExtensions
{
    /// <summary>
    /// Registers Development identity options (always validated). In Development, replaces the
    /// fail-closed accessor with a runtime-gated composite so configuration can enable the adapter
    /// after host construction (for example WebApplicationFactory in-memory settings).
    /// </summary>
    public static IServiceCollection AddDevelopmentRequestIdentity(
        this IServiceCollection services,
        IHostEnvironment environment,
        IConfiguration configuration)
    {
        services.AddOptions<DevelopmentIdentityOptions>()
            .Bind(configuration.GetSection(DevelopmentIdentityOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IValidateOptions<DevelopmentIdentityOptions>, DevelopmentIdentityOptionsValidator>());

        if (!environment.IsDevelopment())
        {
            return services;
        }

        services.AddHttpContextAccessor();
        services.RemoveAll<IExternalRequestIdentityAccessor>();
        services.AddSingleton<UnauthenticatedExternalRequestIdentityAccessor>();
        services.AddScoped<DevelopmentExternalRequestIdentityAccessor>();
        services.AddScoped<IExternalRequestIdentityAccessor>(serviceProvider =>
        {
            var options = serviceProvider.GetRequiredService<IOptions<DevelopmentIdentityOptions>>().Value;
            if (!options.Enabled)
            {
                return serviceProvider.GetRequiredService<UnauthenticatedExternalRequestIdentityAccessor>();
            }

            return serviceProvider.GetRequiredService<DevelopmentExternalRequestIdentityAccessor>();
        });

        services.RemoveAll<ICurrentEmployeeContextResolver>();
        services.AddScoped<DatabaseCurrentEmployeeContextResolver>();
        services.AddScoped<ICurrentEmployeeContextResolver, DevelopmentCurrentEmployeeContextResolver>();

        return services;
    }
}
