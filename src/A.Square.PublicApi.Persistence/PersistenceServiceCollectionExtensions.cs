using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.PublicApi.Persistence;

public static class PersistenceServiceCollectionExtensions
{
    public const string ConnectionStringName = "PublicWebsite";

    public static IServiceCollection AddPersistence(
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

        services.AddDbContext<PublicWebsiteDbContext>(options =>
            options.UseNpgsql(
                connectionString,
                npgsql => npgsql.MigrationsAssembly(typeof(PublicWebsiteDbContext).Assembly.FullName)));

        services
            .AddHealthChecks()
            .AddDbContextCheck<PublicWebsiteDbContext>(
                name: "postgresql",
                tags: ["ready"]);

        return services;
    }
}
