using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.FileStorage.Persistence.Configuration;
using A.Square.InternalSystem.Persistence.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;


namespace A.Square.InternalSystem.Persistence;

public static class InternalPersistenceExtensions
{
    public const string ReadyHealthCheckTag = "ready";

    public static IServiceCollection AddInternalPersistence(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddOptions<InternalDatabaseOptions>()
            .Configure(options => options.ConnectionString = configuration.GetConnectionString("InternalDatabase"))
            .Validate(options => !string.IsNullOrWhiteSpace(options.ConnectionString),
                "ConnectionStrings:InternalDatabase must be supplied through configuration or environment variables.")
            .ValidateOnStart();

        services.AddDbContext<InternalSystemDbContext>((serviceProvider, options) =>
        {
            var connectionString = serviceProvider.GetRequiredService<IOptions<InternalDatabaseOptions>>().Value.ConnectionString!;
            options.UseNpgsql(connectionString, npgsql =>
            {
                npgsql.MigrationsAssembly(typeof(InternalSystemDbContext).Assembly.FullName);
                npgsql.MigrationsHistoryTable("__ef_migrations_history", "internal");
            });
        });
        services.AddScoped<IInternalSystemDbSession>(serviceProvider =>
            serviceProvider.GetRequiredService<InternalSystemDbContext>());
        services.AddScoped<IStoredFileObjectLifecycle, StoredFileObjectLifecycle>();
        foreach (var contributor in InternalModelConfigurationCatalog.CreateApprovedContributors())
        {
            services.AddSingleton<IInternalModelConfigurationContributor>(contributor);
        }

        services.AddScoped<ICurrentEmployeeContextResolver, DatabaseCurrentEmployeeContextResolver>();
        services.AddScoped<IEmployeeIdentityLinkRequestService, DatabaseEmployeeIdentityLinkRequestService>();
        services.AddScoped<INotificationOutboxWriter, EfNotificationOutboxWriter>();
        services.AddHealthChecks()
            .AddDbContextCheck<InternalSystemDbContext>(
                "internal_database",
                tags: [ReadyHealthCheckTag]);

        return services;
    }

    private sealed class InternalDatabaseOptions
    {
        public string? ConnectionString { get; set; }
    }
}
