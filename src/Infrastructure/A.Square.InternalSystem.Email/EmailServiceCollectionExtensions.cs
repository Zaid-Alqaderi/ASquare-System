using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Resend;

namespace A.Square.InternalSystem.Email;

public static class EmailServiceCollectionExtensions
{
    public static IServiceCollection AddEmailInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<ResendOptions>()
            .Bind(configuration.GetSection(ResendOptions.SectionName))
            .Validate(
                options => !string.IsNullOrWhiteSpace(options.FromEmail),
                "Resend:FromEmail must be supplied through configuration or environment variables.")
            .Validate(
                options => !string.IsNullOrWhiteSpace(options.FromName),
                "Resend:FromName must be supplied through configuration or environment variables.")
            .ValidateOnStart();

        services.AddResend(options =>
        {
            options.ApiToken = configuration[$"{ResendOptions.SectionName}:ApiKey"] ?? string.Empty;
            options.ThrowExceptions = true;
        });
        services.AddOptions<ResendClientOptions>()
            .Validate(
                options => !string.IsNullOrWhiteSpace(options.ApiToken),
                "Resend:ApiKey must be supplied through configuration or environment variables.")
            .ValidateOnStart();

        services.AddTransient<IEmailSender, ResendEmailSender>();

        return services;
    }
}
