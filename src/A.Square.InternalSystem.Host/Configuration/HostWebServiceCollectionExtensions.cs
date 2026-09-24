using A.Square.InternalSystem.Careers.Api;
using A.Square.InternalSystem.Chat.Api;
using A.Square.InternalSystem.Identity.Api;
using A.Square.InternalSystem.Organization.Api;
using A.Square.InternalSystem.Website.Cms.Api;
using A.Square.InternalSystem.Website.Content.Api;
using A.Square.InternalSystem.Website.Submissions.Api;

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
                    .WithMethods("GET", "POST", "PUT", "PATCH", "DELETE", "OPTIONS")
                    .AllowAnyHeader()
                    .AllowCredentials());
        });

        return services;
    }

    public static IMvcBuilder AddHostApiControllers(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        return services.AddControllers()
            .AddApplicationPart(typeof(IdentityApiAssemblyMarker).Assembly)
            .AddApplicationPart(typeof(OrganizationApiAssemblyMarker).Assembly)
            .AddApplicationPart(typeof(WebsiteContentApiAssemblyMarker).Assembly)
            .AddApplicationPart(typeof(WebsiteCmsApiAssemblyMarker).Assembly)
            .AddApplicationPart(typeof(CareersApiAssemblyMarker).Assembly)
            .AddApplicationPart(typeof(WebsiteSubmissionsApiAssemblyMarker).Assembly)
            .AddApplicationPart(typeof(ChatController).Assembly)
            .AddInternalChatApi();
    }
}
