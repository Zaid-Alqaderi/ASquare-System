using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Testcontainers.PostgreSql;

namespace A.Square.InternalSystem.PostgreSqlIntegrationTests;

public sealed class PostgreSqlFixture : IAsyncLifetime
{
    public const string InitialInternalFoundationMigrationId = "20260903050237_InitialInternalFoundation";

    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17-alpine")
        .WithDatabase("a_square_internal_test_admin")
        .WithUsername("postgres")
        .WithPassword("testcontainers-only")
        .Build();

    public async ValueTask InitializeAsync() =>
        await _container.StartAsync(TestContext.Current.CancellationToken);

    public async ValueTask DisposeAsync() => await _container.DisposeAsync();

    public Task<PostgreSqlTestDatabase> CreateTestDatabaseAsync(CancellationToken cancellationToken) =>
        CreateTestDatabaseAsync(targetMigration: null, cancellationToken);

    public async Task<PostgreSqlTestDatabase> CreateTestDatabaseAsync(
        CancellationToken cancellationToken,
        bool migrate)
    {
        if (migrate)
        {
            return await CreateTestDatabaseAsync(targetMigration: null, cancellationToken);
        }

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
        return new PostgreSqlTestDatabase(databaseName, adminConnectionString, testConnectionString);
    }

    public async Task<PostgreSqlTestDatabase> CreateTestDatabaseAsync(
        string? targetMigration,
        CancellationToken cancellationToken)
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
            await using var context = testDatabase.CreateDbContext();

            var migrator = context.Database.GetService<IMigrator>();
            await migrator.MigrateAsync(targetMigration, cancellationToken);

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
        var builder = new DbContextOptionsBuilder<InternalSystemDbContext>()
            .UseNpgsql(ConnectionString, npgsql =>
            {
                npgsql.MigrationsAssembly(typeof(InternalSystemDbContext).Assembly.FullName);
                npgsql.MigrationsHistoryTable("__ef_migrations_history", "internal");
            });
        if (interceptors.Length > 0)
        {
            builder.AddInterceptors(interceptors);
        }

        return new InternalSystemDbContext(builder.Options, InternalModelConfigurationCatalog.CreateApprovedContributors());
    }

    public async Task MigrateToAsync(string? targetMigration, CancellationToken cancellationToken)
    {
        await using var context = CreateDbContext();
        var migrator = context.Database.GetService<IMigrator>();
        await migrator.MigrateAsync(targetMigration, cancellationToken);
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

public static class PostgreSqlUpgradePathTestHelpers
{
    /// <summary>
    /// Inserts an employee row using only the columns that have existed on the "employees" table since its
    /// very first migration. Use this (instead of <c>database.Employees.Add(...)</c>) in "upgrade path" tests
    /// that seed data against a database pinned at an old migration checkpoint: EF Core always includes every
    /// mapped property of the *current* compiled model in a generated INSERT (even nullable ones, as explicit
    /// NULLs), so inserting via the normal DbSet would fail once any new nullable column (e.g. "gender") is
    /// added to Employee, because that column does not exist yet at the older checkpoint.
    /// </summary>
    public static Task InsertEmployeeForOldSchemaAsync(
        InternalSystemDbContext database,
        Employee employee,
        CancellationToken cancellationToken)
    {
        var normalizedWorkEmail = employee.WorkEmail.Trim().ToUpperInvariant();
        var rowVersion = Guid.NewGuid();
        return database.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO internal.employees (
                id, employee_number, display_name, work_email, normalized_work_email,
                employment_status, hired_at, activated_at, deactivated_at,
                created_by_employee_id, created_at, updated_at, row_version)
            VALUES (
                {employee.Id}, {employee.EmployeeNumber}, {employee.DisplayName}, {employee.WorkEmail}, {normalizedWorkEmail},
                {employee.EmploymentStatus.ToString()}, {employee.HiredAt}, {employee.ActivatedAt}, {employee.DeactivatedAt},
                {employee.CreatedByEmployeeId}, {employee.CreatedAt}, {employee.UpdatedAt}, {rowVersion})
            """,
            cancellationToken);
    }
}
