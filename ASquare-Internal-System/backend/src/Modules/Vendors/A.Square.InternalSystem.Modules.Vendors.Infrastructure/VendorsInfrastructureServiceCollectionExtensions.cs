using A.Square.InternalSystem.Modules.Vendors.Application;
using A.Square.InternalSystem.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace A.Square.InternalSystem.Modules.Vendors.Infrastructure;

public static class VendorsInfrastructureServiceCollectionExtensions
{
    public static IServiceCollection AddVendorsInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddSingleton<IEntityModelContributor, VendorEntityModelContributor>();
        services.Configure<VendorPolicy>(configuration.GetSection("VendorDirectory"));
        services.AddSingleton<VendorPolicy>(provider =>
            provider.GetRequiredService<IOptions<VendorPolicy>>().Value);
        services.AddSingleton<VendorValidator>();
        services.AddScoped<IVendorRepository, EfVendorRepository>();
        services.AddScoped<EfVendorAuthorization>();
        services.AddScoped<IVendorAuthorization>(provider =>
            provider.GetRequiredService<EfVendorAuthorization>());
        services.AddScoped<IVendorEmployeeIdentityResolver>(provider =>
            provider.GetRequiredService<EfVendorAuthorization>());
        services.AddScoped<IVendorService, VendorDirectoryService>();
        return services;
    }
}
