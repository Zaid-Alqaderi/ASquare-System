using A.Square.PublicApi.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.PublicApi.Modules.ContentGovernance.Infrastructure;

public static class ContentGovernanceInfrastructureServiceCollectionExtensions
{
    public static IServiceCollection AddContentGovernanceInfrastructure(
        this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddSingleton<IEntityModelContributor, ContentGovernanceEntityModelContributor>();

        return services;
    }
}
