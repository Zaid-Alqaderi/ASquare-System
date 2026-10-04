using A.Square.InternalSystem.EmploymentPortal.Application;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.InternalSystem.EmploymentPortal.Infrastructure;

public static class EmploymentPortalInfrastructureExtensions
{
    public static IServiceCollection AddEmploymentPortalInfrastructure(this IServiceCollection services)
    {
        services.AddScoped<IEmploymentPortalActivationDispatcher, IdentityActivationDispatcher>();
        return services;
    }
}
