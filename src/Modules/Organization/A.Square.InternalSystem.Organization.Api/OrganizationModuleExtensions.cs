using A.Square.InternalSystem.Organization.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.InternalSystem.Organization.Api;

public static class OrganizationModuleExtensions
{
    public static IServiceCollection AddOrganizationModule(this IServiceCollection services) =>
        services.AddOrganizationInfrastructure();
}
