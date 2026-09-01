using A.Square.InternalSystem.Modules.Employment.Application;
using A.Square.InternalSystem.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace A.Square.InternalSystem.Modules.Employment.Infrastructure;

public static class EmploymentInfrastructureServiceCollectionExtensions
{
    public static IServiceCollection AddEmploymentInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddSingleton<IEntityModelContributor, EmploymentEntityModelContributor>();
        services.Configure<EmploymentPolicy>(configuration.GetSection("EmploymentPortal"));
        services.AddSingleton<EmploymentPolicy>(provider =>
            provider.GetRequiredService<IOptions<EmploymentPolicy>>().Value);
        services.AddSingleton<EmploymentValidator>();
        services.AddScoped<IEmploymentRepository, EfEmploymentRepository>();
        services.AddScoped<EfEmploymentAuthorization>();
        services.AddScoped<IEmploymentAuthorization>(provider =>
            provider.GetRequiredService<EfEmploymentAuthorization>());
        services.AddScoped<IEmploymentEmployeeIdentityResolver>(provider =>
            provider.GetRequiredService<EfEmploymentAuthorization>());
        services.AddScoped<IEmploymentService, EmploymentPortalService>();
        return services;
    }
}
