using A.Square.PublicApi.Modules.Careers.Application;
using A.Square.PublicApi.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.PublicApi.Modules.Careers.Infrastructure;

public static class CareersInfrastructureServiceCollectionExtensions
{
    public static IServiceCollection AddCareersInfrastructure(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddSingleton<IEntityModelContributor, CareersEntityModelContributor>();
        services.AddScoped<IListCareerOpportunitiesQuery, ListCareerOpportunitiesQuery>();
        services.AddScoped<IGetCareerOpportunityBySlugQuery, GetCareerOpportunityBySlugQuery>();

        return services;
    }
}
