using Microsoft.Extensions.DependencyInjection;

namespace A.Square.InternalSystem.Organization.Infrastructure;

public static class OrganizationInfrastructureExtensions
{
    /// <summary>
    /// Organization currently registers no infrastructure services of its own. Department service
    /// management is a thin HTTP façade over the Website.Submissions Services write path
    /// (<c>IServiceManagementCommands</c> / <c>IServiceManagementQueries</c>).
    /// </summary>
    public static IServiceCollection AddOrganizationInfrastructure(this IServiceCollection services) => services;
}
