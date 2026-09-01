using A.Square.InternalApi.Modules.Chat.Infrastructure;
using A.Square.InternalApi.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace A.Square.InternalApi.Host;

/// <summary>
/// Design-time context factory used by EF tooling to generate the Internal API migrations.
/// Runtime registration remains configuration-driven in <see cref="Program"/>.
/// </summary>
public sealed class InternalSystemDbContextFactory : IDesignTimeDbContextFactory<InternalSystemDbContext>
{
    public InternalSystemDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ASQUARE_INTERNAL_DATABASE");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Set ASQUARE_INTERNAL_DATABASE to a local Internal PostgreSQL connection string before running EF tooling.");
        }

        var options = new DbContextOptionsBuilder<InternalSystemDbContext>()
            .UseNpgsql(
                connectionString,
                npgsql => npgsql.MigrationsAssembly(typeof(InternalSystemDbContext).Assembly.FullName))
            .Options;

        return new InternalSystemDbContext(
            options,
            [
                new ChatEntityModelContributor(),
                new StaffDirectoryModelContributor(),
            ]);
    }
}
