using A.Square.InternalSystem.Careers.Application.Opportunities.GetCareerOpportunityBySlug;
using A.Square.InternalSystem.Careers.Application.Opportunities.ListCareerOpportunities;
using A.Square.InternalSystem.Careers.Application.Ports;
using A.Square.InternalSystem.Careers.Infrastructure.Persistence.Seeding;
using A.Square.InternalSystem.Careers.Infrastructure.Queries;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.InternalSystem.Careers.Infrastructure;

public static class CareersInfrastructureExtensions
{
    public static IServiceCollection AddCareersInfrastructure(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddScoped<IPublishedCareerOpportunityQueries, PublishedCareerOpportunityQueries>();
        services.AddScoped<IListCareerOpportunities, ListCareerOpportunitiesHandler>();
        services.AddScoped<IGetCareerOpportunityBySlug, GetCareerOpportunityBySlugHandler>();
        services.AddScoped<CareersDevelopmentSeeder>();
        return services;
    }
}
