using Microsoft.EntityFrameworkCore;
using Npgsql;
using Testcontainers.PostgreSql;

namespace A.Square.InternalSystem.PostgreSqlIntegrationTests;

/// <summary>
/// Verifies website SoT migrations apply cleanly on top of an existing System DB
/// that already has migrations through AddMachineClientScopes.
/// </summary>
public sealed class WebsiteSourceOfTruthIncrementalMigrationTests
{
    [Fact]
    public async Task Existing_system_db_applies_website_sot_and_canonical_department_ownership()
    {
        await using var container = new PostgreSqlBuilder("postgres:17-alpine")
            .WithDatabase("a_square_incremental")
            .WithUsername("postgres")
            .WithPassword("testcontainers-only")
            .Build();
        await container.StartAsync(TestContext.Current.CancellationToken);

        var connectionString = container.GetConnectionString();
        await using (var baseline = CreateContext(connectionString))
        {
            await baseline.Database.MigrateAsync(
                "20260913123411_AddMachineClientScopes",
                TestContext.Current.CancellationToken);
        }

        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using (var before = connection.CreateCommand())
        {
            before.CommandText =
                """
                SELECT COUNT(*)::int
                FROM information_schema.tables
                WHERE table_schema = 'internal' AND table_name = 'website_departments';
                """;
            Assert.Equal(0, await before.ExecuteScalarAsync(TestContext.Current.CancellationToken));
        }

        await using (var afterMigrate = CreateContext(connectionString))
        {
            await afterMigrate.Database.MigrateAsync(TestContext.Current.CancellationToken);
        }

        await using (var after = connection.CreateCommand())
        {
            after.CommandText =
                """
                SELECT COUNT(*)::int FROM internal.website_departments;
                """;
            Assert.Equal(3, await after.ExecuteScalarAsync(TestContext.Current.CancellationToken));
        }

        await using (var orgCols = connection.CreateCommand())
        {
            orgCols.CommandText =
                """
                SELECT COUNT(*)::int
                FROM internal.website_departments
                WHERE organization_department_id IS NOT NULL;
                """;
            Assert.Equal(3, await orgCols.ExecuteScalarAsync(TestContext.Current.CancellationToken));
        }

        await using (var links = connection.CreateCommand())
        {
            links.CommandText =
                """
                SELECT COUNT(*)::int
                FROM information_schema.tables
                WHERE table_schema = 'internal'
                  AND table_name = 'website_department_organization_links';
                """;
            Assert.Equal(0, await links.ExecuteScalarAsync(TestContext.Current.CancellationToken));
        }

        await using (var org = connection.CreateCommand())
        {
            org.CommandText = "SELECT COUNT(*)::int FROM internal.departments;";
            Assert.Equal(3, await org.ExecuteScalarAsync(TestContext.Current.CancellationToken));
        }

        await using (var history = connection.CreateCommand())
        {
            history.CommandText =
                """
                SELECT COUNT(*)::int
                FROM internal.__ef_migrations_history
                WHERE "MigrationId" IN (
                  '20260916104546_AddWebsiteSourceOfTruth',
                  '20260916132411_AddCanonicalDepartmentOwnership'
                );
                """;
            Assert.Equal(2, await history.ExecuteScalarAsync(TestContext.Current.CancellationToken));
        }
    }

    private static A.Square.InternalSystem.Persistence.InternalSystemDbContext CreateContext(string connectionString)
    {
        var options = ModelSchemaSync.AllowPendingModelChanges(
                new DbContextOptionsBuilder<A.Square.InternalSystem.Persistence.InternalSystemDbContext>()
                    .UseNpgsql(connectionString, npgsql =>
                    {
                        npgsql.MigrationsAssembly(
                            typeof(A.Square.InternalSystem.Persistence.InternalSystemDbContext).Assembly.FullName);
                        npgsql.MigrationsHistoryTable("__ef_migrations_history", "internal");
                    }))
            .Options;

        return new A.Square.InternalSystem.Persistence.InternalSystemDbContext(
            options,
            A.Square.InternalSystem.Persistence.InternalModelConfigurationCatalog.CreateApprovedContributors());
    }
}
