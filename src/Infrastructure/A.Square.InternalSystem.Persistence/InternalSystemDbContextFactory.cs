using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace A.Square.InternalSystem.Persistence;

public sealed class InternalSystemDbContextFactory : IDesignTimeDbContextFactory<InternalSystemDbContext>
{
    public InternalSystemDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<InternalSystemDbContext>()
            .UseNpgsql(
                "Host=localhost;Database=a_square_internal_design",
                npgsql =>
                {
                    npgsql.MigrationsAssembly(typeof(InternalSystemDbContext).Assembly.FullName);
                    npgsql.MigrationsHistoryTable("__ef_migrations_history", "internal");
                })
            .Options;

        return new InternalSystemDbContext(options, InternalModelConfigurationCatalog.CreateApprovedContributors());
    }
}
