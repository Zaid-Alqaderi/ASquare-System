using Microsoft.Extensions.DependencyInjection;

namespace A.Square.InternalApi.Modules.Departments.Application;

public static class InternalDepartmentsServiceCollectionExtensions
{
    public static IServiceCollection AddInternalDepartmentsApplication(this IServiceCollection services)
    {
        services.AddScoped<IServiceManagementService, ServiceManagementService>();
        return services;
    }
}
