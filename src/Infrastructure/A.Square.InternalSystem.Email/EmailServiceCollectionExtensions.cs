using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Resend;

namespace A.Square.InternalSystem.Email;

public static class EmailServiceCollectionExtensions
{
    public static IServiceCollection AddEmailInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);

        var options = services.AddOptions<ResendOptions>()
            .Bind(configuration.GetSection(ResendOptions.SectionName))
            .Validate(
                settings => !string.IsNullOrWhiteSpace(settings.FromEmail),
                "Resend:FromEmail must be supplied through configuration or environment variables.")
            .Validate(
                settings => !string.IsNullOrWhiteSpace(settings.FromName),
                "Resend:FromName must be supplied through configuration or environment variables.");

        if (environment.IsDevelopment())
        {
            options.Validate(
                settings => !string.IsNullOrWhiteSpace(settings.DevelopmentRecipient),
                "Resend:DevelopmentRecipient must be supplied in Development.");
        }

        options.ValidateOnStart();

        services.AddResend(clientOptions =>
        {
            clientOptions.ApiToken = configuration[$"{ResendOptions.SectionName}:ApiKey"] ?? string.Empty;
            clientOptions.ThrowExceptions = true;
        });
        services.AddOptions<ResendClientOptions>()
            .Validate(
                clientOptions => !string.IsNullOrWhiteSpace(clientOptions.ApiToken),
                "Resend:ApiKey must be supplied through configuration or environment variables.")
            .ValidateOnStart();

        services.AddTransient<IEmailSender, ResendEmailSender>();

        return services;
    }
}
