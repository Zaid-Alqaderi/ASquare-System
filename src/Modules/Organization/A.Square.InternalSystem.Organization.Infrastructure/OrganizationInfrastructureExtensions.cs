using A.Square.InternalSystem.Organization.Application.ServiceManagement;
using A.Square.InternalSystem.Organization.Infrastructure.ServiceManagement;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.InternalSystem.Organization.Infrastructure;

public static class OrganizationInfrastructureExtensions
{
    public static IServiceCollection AddOrganizationInfrastructure(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddScoped<IServiceManagementService, EfServiceManagementService>();
        return services;
    }
}
