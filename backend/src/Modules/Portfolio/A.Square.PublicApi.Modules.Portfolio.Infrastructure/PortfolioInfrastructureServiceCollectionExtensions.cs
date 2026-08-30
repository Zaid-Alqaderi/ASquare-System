using A.Square.PublicApi.Modules.Portfolio.Application;
using A.Square.PublicApi.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.PublicApi.Modules.Portfolio.Infrastructure;

public static class PortfolioInfrastructureServiceCollectionExtensions
{
    public static IServiceCollection AddPortfolioInfrastructure(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddSingleton<IEntityModelContributor, PortfolioEntityModelContributor>();
        services.AddScoped<IListPortfolioItemsQuery, ListPortfolioItemsQuery>();

        return services;
    }
}
