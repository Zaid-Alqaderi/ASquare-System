using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.InternalSystem.Persistence;

public static class PersistenceServiceCollectionExtensions
{
    public const string ConnectionStringName = "InternalSystem";

    public static IServiceCollection AddInternalSystemPersistence(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        var connectionString = configuration.GetConnectionString(ConnectionStringName);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"Connection string '{ConnectionStringName}' is not configured.");
        }

        services.AddSingleton<IEntityModelContributor, FoundationEntityModelContributor>();
        services.AddDbContext<InternalSystemDbContext>(options => options.UseNpgsql(connectionString));
        services
            .AddHealthChecks()
            .AddDbContextCheck<InternalSystemDbContext>("postgresql", tags: ["ready"]);

        return services;
    }
}
