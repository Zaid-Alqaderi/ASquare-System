using A.Square.PublicApi.Modules.CompanyContent.Application;
using A.Square.PublicApi.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.PublicApi.Modules.CompanyContent.Infrastructure;

public static class CompanyContentInfrastructureServiceCollectionExtensions
{
    public static IServiceCollection AddCompanyContentInfrastructure(
        this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddSingleton<IEntityModelContributor, CompanyContentEntityModelContributor>();
        services.AddScoped<IGetSiteProfileQuery, GetSiteProfileQuery>();

        return services;
    }
}
