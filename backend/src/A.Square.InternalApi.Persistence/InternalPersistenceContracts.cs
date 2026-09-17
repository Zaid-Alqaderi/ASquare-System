using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.InternalApi.Persistence;

public interface IInternalModelContributor
{
    void Configure(ModelBuilder modelBuilder);
}

public sealed class InternalSystemDbContext(
    DbContextOptions<InternalSystemDbContext> options,
    IEnumerable<IInternalModelContributor> contributors) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        foreach (var contributor in contributors)
        {
            contributor.Configure(modelBuilder);
        }
    }
}

public static class InternalPersistenceServiceCollectionExtensions
{
    public const string ConnectionStringName = "InternalDatabase";

    public static bool AddInternalPersistence(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        var connectionString = configuration.GetConnectionString(ConnectionStringName);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return false;
        }

        services.AddDbContext<InternalSystemDbContext>(options =>
            options.UseNpgsql(
                connectionString,
                npgsql => npgsql.MigrationsAssembly(typeof(InternalSystemDbContext).Assembly.FullName)));
        return true;
    }
}
