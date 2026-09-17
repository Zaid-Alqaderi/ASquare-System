using A.Square.InternalSystem.Careers.Application;
using A.Square.InternalSystem.ContentGovernance.Application;
using A.Square.InternalSystem.Departments.Application;
using A.Square.InternalSystem.Submissions.Application;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Azure.Identity;

namespace A.Square.InternalSystem.WebsiteIntegration;

public static class WebsiteApiIntegrationServiceCollectionExtensions
{
    public static IServiceCollection AddWebsiteApiIntegration(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddOptions<WebsiteApiOptions>()
            .Bind(configuration.GetSection(WebsiteApiOptions.SectionName))
            .Validate(
                options => !options.ManagementEnabled ||
                    (WebsiteApiOptions.IsSafeBaseUrl(options.BaseUrl) &&
                     Uri.TryCreate(options.Authentication.Scope, UriKind.Absolute, out _)),
                "WebsiteApi management requires a safe HTTPS/loopback BaseUrl and an absolute workload authentication Scope.")
            .ValidateOnStart();
        var auth = configuration.GetSection($"{WebsiteApiOptions.SectionName}:Authentication").Get<WebsiteApiAuthenticationOptions>();
        if (auth is not null && Uri.TryCreate(auth.Scope, UriKind.Absolute, out _))
        {
            services.AddSingleton<IWebsiteApiRequestAuthenticator>(_ => new WorkloadIdentityWebsiteApiRequestAuthenticator(auth));
        }
        else
        {
            services.TryAddSingleton<IWebsiteApiRequestAuthenticator, UnavailableWebsiteApiRequestAuthenticator>();
        }
        services.AddHttpClient<WebsiteApiTransport>((provider, client) =>
        {
            var options = provider.GetRequiredService<IOptions<WebsiteApiOptions>>().Value;
            if (Uri.TryCreate(options.BaseUrl, UriKind.Absolute, out var baseUri))
            {
                client.BaseAddress = baseUri;
            }

            var timeoutSeconds = Math.Clamp(options.TimeoutSeconds, 1, 60);
            client.Timeout = TimeSpan.FromSeconds(timeoutSeconds);
        });
        services.AddScoped<IWebsitePublicReadClient, WebsitePublicReadClient>();
        services.AddScoped<IContentManagementService, WebsiteContentManagementService>();
        services.AddScoped<ICareerOpportunityManagementService, WebsiteCareerOpportunityManagementService>();
        services.AddScoped<IServiceManagementService, WebsiteServiceManagementService>();
        services.AddScoped<ISubmissionManagementService, WebsiteSubmissionManagementService>();
        return services;
    }
}
