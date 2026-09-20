using A.Square.InternalSystem.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;
using Testcontainers.PostgreSql;

namespace A.Square.InternalSystem.PostgreSqlIntegrationTests;

public sealed class PostgreSqlFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17-alpine")
        .WithDatabase("a_square_internal_test_admin")
        .WithUsername("postgres")
        .WithPassword("testcontainers-only")
        .Build();

    public async ValueTask InitializeAsync() =>
        await _container.StartAsync(TestContext.Current.CancellationToken);

    public async ValueTask DisposeAsync() => await _container.DisposeAsync();

    public async Task<PostgreSqlTestDatabase> CreateTestDatabaseAsync(
        CancellationToken cancellationToken,
        bool migrate = true)
    {
        var databaseName = $"a_square_test_{Guid.NewGuid():N}";
        var adminConnectionString = new NpgsqlConnectionStringBuilder(_container.GetConnectionString())
        {
            Pooling = false,
        }.ConnectionString;

        await using (var admin = new NpgsqlConnection(adminConnectionString))
        {
            await admin.OpenAsync(cancellationToken);
            await using var create = new NpgsqlCommand($"CREATE DATABASE {databaseName}", admin);
            await create.ExecuteNonQueryAsync(cancellationToken);
        }

        var testConnectionString = new NpgsqlConnectionStringBuilder(adminConnectionString)
        {
            Database = databaseName,
        }.ConnectionString;
        var testDatabase = new PostgreSqlTestDatabase(databaseName, adminConnectionString, testConnectionString);
        try
        {
            if (migrate)
            {
                await using var context = testDatabase.CreateDbContext();
                await context.Database.MigrateAsync(cancellationToken);
            }

            return testDatabase;
        }
        catch
        {
            await testDatabase.DisposeAsync();
            throw;
        }
    }
}

public sealed class PostgreSqlTestDatabase(
    string databaseName,
    string adminConnectionString,
    string connectionString) : IAsyncDisposable
{
    public string DatabaseName { get; } = databaseName;

    public string ConnectionString { get; } = connectionString;

    public InternalSystemDbContext CreateDbContext(params IInterceptor[] interceptors)
    {
        var optionsBuilder = new DbContextOptionsBuilder<InternalSystemDbContext>()
            .UseNpgsql(ConnectionString, npgsql =>
            {
                npgsql.MigrationsAssembly(typeof(InternalSystemDbContext).Assembly.FullName);
                npgsql.MigrationsHistoryTable("__ef_migrations_history", "internal");
            });
        if (interceptors.Length > 0)
        {
            optionsBuilder.AddInterceptors(interceptors);
        }

        return new InternalSystemDbContext(
            optionsBuilder.Options,
            InternalModelConfigurationCatalog.CreateApprovedContributors());
    }

    public async ValueTask DisposeAsync()
    {
        await using var admin = new NpgsqlConnection(adminConnectionString);
        await admin.OpenAsync();
        await using (var terminate = new NpgsqlCommand(
                         "SELECT pg_terminate_backend(pid) FROM pg_stat_activity WHERE datname = @database_name AND pid <> pg_backend_pid()",
                         admin))
        {
            terminate.Parameters.AddWithValue("database_name", DatabaseName);
            await terminate.ExecuteNonQueryAsync();
        }

        await using var drop = new NpgsqlCommand($"DROP DATABASE IF EXISTS {DatabaseName}", admin);
        await drop.ExecuteNonQueryAsync();
    }
}

[CollectionDefinition(Name)]
public sealed class PostgreSqlCollection : ICollectionFixture<PostgreSqlFixture>
{
    public const string Name = "PostgreSQL foundation";
}
