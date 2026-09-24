using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace A.Square.InternalSystem.Turnstile;

public static class TurnstileServiceCollectionExtensions
{
    public static IServiceCollection AddTurnstileInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);

        services.AddOptions<TurnstileOptions>()
            .Bind(configuration.GetSection(TurnstileOptions.SectionName));

        if (environment.IsEnvironment("Testing"))
        {
            services.AddSingleton<ITurnstileVerifier, TestingBypassTurnstileVerifier>();
            return services;
        }

        var secret = configuration[$"{TurnstileOptions.SectionName}:SecretKey"];
        if (string.IsNullOrWhiteSpace(secret))
        {
            services.AddSingleton<ITurnstileVerifier, UnconfiguredTurnstileVerifier>();
            return services;
        }

        services.AddHttpClient(CloudflareTurnstileVerifier.HttpClientName);
        services.AddSingleton<ITurnstileVerifier, CloudflareTurnstileVerifier>();
        return services;
    }
}
