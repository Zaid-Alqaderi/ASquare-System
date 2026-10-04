using A.Square.InternalSystem.Organization.Application.Provisioning;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace A.Square.InternalSystem.Organization.Infrastructure;

public static class OrganizationInfrastructureExtensions
{
    /// <summary>
    /// Registers Organization's application services. Department service management remains a thin HTTP
    /// façade over the Website.Submissions Services write path
    /// (<c>IServiceManagementCommands</c> / <c>IServiceManagementQueries</c>).
    /// </summary>
    public static IServiceCollection AddOrganizationInfrastructure(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<IEmployeeProvisioningService, EmployeeProvisioningService>();
        return services;
    }
}
