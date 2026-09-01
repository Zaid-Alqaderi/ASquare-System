using A.Square.InternalSystem.Modules.Tasks.Application;
using A.Square.InternalSystem.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace A.Square.InternalSystem.Modules.Tasks.Infrastructure;

public static class TasksInfrastructureServiceCollectionExtensions
{
    public static IServiceCollection AddTasksInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddSingleton<IEntityModelContributor, TaskEntityModelContributor>();
        services.Configure<TaskPolicy>(configuration.GetSection("TaskManagement"));
        services.AddSingleton<TaskPolicy>(provider => provider.GetRequiredService<IOptions<TaskPolicy>>().Value);
        services.AddSingleton<TaskValidator>();
        services.AddSingleton<ITaskArchivedAccessPolicy, PendingTaskArchivedAccessPolicy>();
        services.AddScoped<ITaskRepository, EfTaskRepository>();
        services.AddScoped<EfTaskAuthorization>();
        services.AddScoped<ITaskAuthorization>(provider => provider.GetRequiredService<EfTaskAuthorization>());
        services.AddScoped<ITaskEmployeeIdentityResolver>(provider => provider.GetRequiredService<EfTaskAuthorization>());
        services.AddScoped<ITaskService, TaskManagementService>();
        return services;
    }
}
