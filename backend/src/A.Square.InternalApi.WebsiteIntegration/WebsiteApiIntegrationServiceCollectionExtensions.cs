using A.Square.InternalApi.Modules.Careers.Application;
using A.Square.InternalApi.Modules.ContentGovernance.Application;
using A.Square.InternalApi.Modules.Departments.Application;
using A.Square.InternalApi.Modules.Submissions.Application;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Azure.Identity;

namespace A.Square.InternalApi.WebsiteIntegration;

public static class WebsiteApiIntegrationServiceCollectionExtensions
{
    public static IServiceCollection AddWebsiteApiIntegration(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddOptions<WebsiteApiOptions>()
            .Bind(configuration.GetSection(WebsiteApiOptions.SectionName));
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
        services.TryAddSingleton<IContentManagementService, UnavailableContentManagementService>();
        services.TryAddSingleton<ICareerOpportunityManagementService, UnavailableCareerOpportunityManagementService>();
        services.TryAddSingleton<IServiceManagementService, UnavailableServiceManagementService>();
        services.TryAddSingleton<ISubmissionManagementService, UnavailableSubmissionManagementService>();
        return services;
    }
}
