using A.Square.PublicApi.Modules.Departments.Domain;
using A.Square.PublicApi.Modules.Departments.Infrastructure;
using A.Square.PublicApi.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace A.Square.PublicApi.IntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class ServiceSlugConstraintsPostgreSqlTests
{
    private readonly PostgreSqlFixture _fixture;

    public ServiceSlugConstraintsPostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Slug_is_required_and_rejects_null_insert()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();

        var exception = await Assert.ThrowsAsync<PostgresException>(async () =>
        {
            await dbContext.Database.ExecuteSqlRawAsync(
                """
                INSERT INTO services (
                    id,
                    department_id,
                    slug,
                    title,
                    description,
                    is_published,
                    display_order,
                    created_at,
                    updated_at)
                VALUES (
                    {0},
                    {1},
                    NULL,
                    'Null Slug Service',
                    'Must fail NOT NULL on slug.',
                    TRUE,
                    50,
                    {2},
                    {2});
                """,
                Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddd01"),
                DepartmentSeedData.ItSolutionsId,
                DepartmentSeedData.SeedTimestamp);
        });

        Assert.Equal("23502", exception.SqlState);
        Assert.Contains("slug", exception.MessageText, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Duplicate_slug_within_same_department_fails_unique_index()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();

        dbContext.Set<Service>().Add(
            CreateService(
                Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddd02"),
                DepartmentSeedData.ItSolutionsId,
                ServiceSeedData.SoftwareEngineeringSlug,
                "Duplicate Slug Service"));

        var exception = await Assert.ThrowsAsync<DbUpdateException>(
            () => dbContext.SaveChangesAsync(CancellationToken.None));
        var postgresException = Assert.IsType<PostgresException>(exception.InnerException);
        Assert.Equal("23505", postgresException.SqlState);
        Assert.Contains(
            "ux_services_department_id_slug",
            postgresException.ConstraintName ?? postgresException.MessageText,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task Same_slug_across_different_departments_succeeds()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();

        const string sharedSlug = "shared-cross-department-slug";
        dbContext.Set<Service>().Add(
            CreateService(
                Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddd03"),
                DepartmentSeedData.ItSolutionsId,
                sharedSlug,
                "IT Shared Slug Service"));
        dbContext.Set<Service>().Add(
            CreateService(
                Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddd04"),
                DepartmentSeedData.MarketingId,
                sharedSlug,
                "Marketing Shared Slug Service"));

        await dbContext.SaveChangesAsync(CancellationToken.None);

        var matching = await dbContext.Set<Service>()
            .AsNoTracking()
            .Where(service => service.Slug == sharedSlug)
            .OrderBy(service => service.DepartmentId)
            .ToListAsync(CancellationToken.None);

        Assert.Equal(2, matching.Count);
        Assert.Equal(DepartmentSeedData.ItSolutionsId, matching[0].DepartmentId);
        Assert.Equal(DepartmentSeedData.MarketingId, matching[1].DepartmentId);
    }

    [Fact]
    public async Task Candidate_key_ak_services_id_department_id_exists()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        await dbContext.Database.OpenConnectionAsync(CancellationToken.None);

        await using var command = dbContext.Database.GetDbConnection().CreateCommand();
        command.CommandText =
            """
            SELECT kcu.column_name
            FROM information_schema.table_constraints tc
            JOIN information_schema.key_column_usage kcu
              ON tc.constraint_name = kcu.constraint_name
             AND tc.table_schema = kcu.table_schema
            WHERE tc.table_schema = 'public'
              AND tc.table_name = 'services'
              AND tc.constraint_type = 'UNIQUE'
              AND tc.constraint_name = 'ak_services_id_department_id'
            ORDER BY kcu.ordinal_position;
            """;

        var columns = new List<string>();
        await using var reader = await command.ExecuteReaderAsync(CancellationToken.None);
        while (await reader.ReadAsync(CancellationToken.None))
        {
            columns.Add(reader.GetString(0));
        }

        Assert.Equal(["id", "department_id"], columns);
    }

    [Theory]
    [InlineData("Invalid_Slug")]
    [InlineData("UPPERCASE")]
    [InlineData("-leading-dash")]
    [InlineData("trailing-dash-")]
    [InlineData("spaced slug")]
    [InlineData("double--dash")]
    public async Task Invalid_kebab_slug_fails_check_constraint(string slug)
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();

        dbContext.Set<Service>().Add(
            CreateService(
                Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddd05"),
                DepartmentSeedData.ItSolutionsId,
                slug,
                "Invalid Kebab Slug Service"));

        var exception = await Assert.ThrowsAsync<DbUpdateException>(
            () => dbContext.SaveChangesAsync(CancellationToken.None));
        var postgresException = Assert.IsType<PostgresException>(exception.InnerException);
        Assert.Equal("23514", postgresException.SqlState);
        Assert.Contains(
            "ck_services_slug_kebab",
            postgresException.ConstraintName ?? postgresException.MessageText,
            StringComparison.Ordinal);
    }

    private static Service CreateService(
        Guid id,
        Guid departmentId,
        string slug,
        string title) =>
        new()
        {
            Id = id,
            DepartmentId = departmentId,
            Slug = slug,
            Title = title,
            Description = "Temporary service used for slug constraint verification.",
            IsPublished = false,
            DisplayOrder = 40,
            CreatedAt = DepartmentSeedData.SeedTimestamp,
            UpdatedAt = DepartmentSeedData.SeedTimestamp,
        };
}
