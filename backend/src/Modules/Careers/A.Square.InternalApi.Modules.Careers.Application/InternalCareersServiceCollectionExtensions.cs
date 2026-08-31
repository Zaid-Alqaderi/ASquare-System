using Microsoft.Extensions.DependencyInjection;

namespace A.Square.InternalApi.Modules.Careers.Application;

public static class InternalCareersServiceCollectionExtensions
{
    public static IServiceCollection AddInternalCareersApplication(this IServiceCollection services)
    {
        services.AddScoped<ICareerOpportunityManagementService, CareerOpportunityManagementService>();
        return services;
    }
}
