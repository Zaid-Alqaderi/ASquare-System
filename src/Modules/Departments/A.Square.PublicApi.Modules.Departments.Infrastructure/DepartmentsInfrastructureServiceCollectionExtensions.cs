using A.Square.PublicApi.Modules.Departments.Application;
using A.Square.PublicApi.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.PublicApi.Modules.Departments.Infrastructure;

public static class DepartmentsInfrastructureServiceCollectionExtensions
{
    public static IServiceCollection AddDepartmentsInfrastructure(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddSingleton<IEntityModelContributor, DepartmentsEntityModelContributor>();
        services.AddScoped<IListDepartmentsQuery, ListDepartmentsQuery>();

        return services;
    }
}
