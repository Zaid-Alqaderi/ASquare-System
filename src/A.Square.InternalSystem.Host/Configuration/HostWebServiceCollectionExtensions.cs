using System.Text.Json.Serialization;
using A.Square.InternalSystem.Careers.Api;
using A.Square.InternalSystem.Chat.Api;
using A.Square.InternalSystem.Identity.Api;
using A.Square.InternalSystem.Organization.Api;
using A.Square.InternalSystem.Website.Cms.Api;
using A.Square.InternalSystem.Website.Content.Api;
using A.Square.InternalSystem.Website.Submissions.Api;
using Microsoft.AspNetCore.Cors.Infrastructure;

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

        services.AddCors();
        // Registered after AddCors so it replaces the default provider: the policy depends on the request path.
        // Built lazily so configuration added after Program.cs runs (e.g. test hosts) is honoured.
        services.AddSingleton<ICorsPolicyProvider>(serviceProvider =>
        {
            var resolvedConfiguration = serviceProvider.GetRequiredService<IConfiguration>();
            return new InternalCorsPolicyProvider(
                InternalFrontendOrigins.Resolve(resolvedConfiguration, environment),
                InternalFrontendOrigins.ResolvePublicSite(resolvedConfiguration));
        });

        return services;
    }

    public static IMvcBuilder AddHostApiControllers(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.ConfigureHttpJsonOptions(options =>
            options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

        return services.AddControllers()
            .AddJsonOptions(options =>
                options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()))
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
