using A.Square.PublicApi.Modules.Departments.Application;
using A.Square.PublicApi.Modules.Departments.Domain;
using A.Square.PublicApi.Modules.Departments.Infrastructure;
using A.Square.PublicApi.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Testcontainers.PostgreSql;

namespace A.Square.PublicApi.IntegrationTests;

public sealed class PostgreSqlFixture : IAsyncLifetime
{
    public PostgreSqlContainer Container { get; } = new PostgreSqlBuilder()
        .WithImage("postgres:18")
        .WithDatabase("asquare_public_test")
        .WithUsername("asquare")
        .WithPassword("asquare_dev")
        .Build();

    public string ConnectionString => Container.GetConnectionString();

    public async Task InitializeAsync()
    {
        await Container.StartAsync();
    }

    public async Task DisposeAsync()
    {
        await Container.DisposeAsync();
    }
}

[CollectionDefinition(Name)]
public sealed class PostgreSqlCollection : ICollectionFixture<PostgreSqlFixture>
{
    public const string Name = "postgresql";
}

[Collection(PostgreSqlCollection.Name)]
public sealed class DepartmentsPostgreSqlTests
{
    private readonly PostgreSqlFixture _fixture;

    public DepartmentsPostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Migrations_create_only_departments_table_for_this_slice()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();

        await using var command = dbContext.Database.GetDbConnection().CreateCommand();
        await dbContext.Database.OpenConnectionAsync();
        command.CommandText =
            """
            SELECT table_name
            FROM information_schema.tables
            WHERE table_schema = 'public'
              AND table_type = 'BASE TABLE'
            ORDER BY table_name;
            """;

        var tables = new List<string>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            tables.Add(reader.GetString(0));
        }

        Assert.Contains("__EFMigrationsHistory", tables);
        Assert.Contains("departments", tables);
        Assert.DoesNotContain("services", tables);
        Assert.Equal(2, tables.Count);
    }

    [Fact]
    public async Task InitialDepartments_migration_inserts_deterministic_seed_rows()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();

        var departments = await dbContext.Set<Department>()
            .AsNoTracking()
            .OrderBy(department => department.Id)
            .ToListAsync();

        Assert.Equal(4, departments.Count);

        AssertSeedRow(
            departments.Single(department => department.Id == DepartmentSeedData.ItSolutionsId),
            DepartmentSeedData.ItSolutionsName,
            DepartmentSeedData.ItSolutionsSlug,
            DepartmentSeedData.ItSolutionsSummary,
            DepartmentSeedData.ItSolutionsDescription,
            isPublished: true,
            displayOrder: 1);

        AssertSeedRow(
            departments.Single(department => department.Id == DepartmentSeedData.EventCoordinationId),
            DepartmentSeedData.EventCoordinationName,
            DepartmentSeedData.EventCoordinationSlug,
            DepartmentSeedData.EventCoordinationSummary,
            DepartmentSeedData.EventCoordinationDescription,
            isPublished: true,
            displayOrder: 2);

        AssertSeedRow(
            departments.Single(department => department.Id == DepartmentSeedData.MarketingId),
            DepartmentSeedData.MarketingName,
            DepartmentSeedData.MarketingSlug,
            DepartmentSeedData.MarketingSummary,
            DepartmentSeedData.MarketingDescription,
            isPublished: true,
            displayOrder: 3);

        AssertSeedRow(
            departments.Single(department => department.Id == DepartmentSeedData.UnpublishedId),
            DepartmentSeedData.UnpublishedName,
            DepartmentSeedData.UnpublishedSlug,
            DepartmentSeedData.UnpublishedSummary,
            DepartmentSeedData.UnpublishedDescription,
            isPublished: false,
            displayOrder: 0);
    }

    [Fact]
    public async Task List_query_returns_published_only_in_deterministic_order()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var query = scope.ServiceProvider.GetRequiredService<IListDepartmentsQuery>();

        var result = await query.ExecuteAsync(CancellationToken.None);

        Assert.Equal(
            [
                DepartmentSeedData.ItSolutionsSlug,
                DepartmentSeedData.EventCoordinationSlug,
                DepartmentSeedData.MarketingSlug,
            ],
            result.Select(item => item.Slug).ToArray());
        Assert.DoesNotContain(result, item => item.Slug == DepartmentSeedData.UnpublishedSlug);
    }

    [Fact]
    public async Task Secondary_slug_ordering_is_deterministic_for_equal_display_order()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();

        dbContext.Set<Department>().Add(
            new Department
            {
                Id = Guid.Parse("22222222-2222-2222-2222-222222222201"),
                Name = "Alpha Peer",
                Slug = "aaa-peer",
                Summary = "Same display order as IT Solutions for secondary-order verification.",
                Description = "Temporary row for ordering proof.",
                IsPublished = true,
                DisplayOrder = 1,
                CreatedAt = DepartmentSeedData.SeedTimestamp,
                UpdatedAt = DepartmentSeedData.SeedTimestamp,
            });
        await dbContext.SaveChangesAsync();

        var query = scope.ServiceProvider.GetRequiredService<IListDepartmentsQuery>();
        var result = await query.ExecuteAsync(CancellationToken.None);

        Assert.Equal("aaa-peer", result[0].Slug);
        Assert.Equal(DepartmentSeedData.ItSolutionsSlug, result[1].Slug);
    }

    [Fact]
    public async Task Ready_is_healthy_when_postgresql_is_reachable()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        using var response = await harness.Client.GetAsync("/health/ready");
        var body = (await response.Content.ReadAsStringAsync()).Trim();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", body);
    }

    [Fact]
    public async Task Ready_is_unhealthy_and_live_stays_healthy_when_postgresql_is_unreachable()
    {
        await using var factory = new PostgresWebApplicationFactory(
            "Host=127.0.0.1;Port=1;Database=asquare_unreachable;Username=asquare;Password=asquare_dev;Timeout=1;Command Timeout=1;Pooling=false;Cancellation Timeout=1");
        using var client = factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
            });

        using var readyResponse = await client.GetAsync("/health/ready");
        var readyBody = (await readyResponse.Content.ReadAsStringAsync()).Trim();
        Assert.Equal(HttpStatusCode.ServiceUnavailable, readyResponse.StatusCode);
        Assert.Equal("Unhealthy", readyBody);

        using var liveResponse = await client.GetAsync("/health/live");
        var liveBody = (await liveResponse.Content.ReadAsStringAsync()).Trim();
        Assert.Equal(HttpStatusCode.OK, liveResponse.StatusCode);
        Assert.Equal("Healthy", liveBody);
    }

    [Fact]
    public async Task Live_remains_healthy_independently()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        using var response = await harness.Client.GetAsync("/health/live");
        var body = (await response.Content.ReadAsStringAsync()).Trim();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", body);
    }

    [Fact]
    public async Task Departments_endpoint_returns_seeded_published_cards_with_cache_policy()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        using var response = await harness.Client.GetAsync("/api/v1/departments");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        Assert.NotNull(response.Headers.CacheControl);
        Assert.True(response.Headers.CacheControl.Public);
        Assert.Equal(TimeSpan.FromMinutes(5), response.Headers.CacheControl.MaxAge);

        var payload = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(JsonValueKind.Array, payload.ValueKind);
        Assert.Equal(3, payload.GetArrayLength());

        var first = payload[0];
        Assert.Equal(DepartmentSeedData.ItSolutionsSlug, first.GetProperty("slug").GetString());
        Assert.Equal(DepartmentSeedData.ItSolutionsName, first.GetProperty("name").GetString());
        Assert.Equal(DepartmentSeedData.ItSolutionsSummary, first.GetProperty("summary").GetString());
        Assert.False(first.TryGetProperty("id", out _));
        Assert.False(first.TryGetProperty("description", out _));
        Assert.False(first.TryGetProperty("isPublished", out _));

        var slugs = payload.EnumerateArray()
            .Select(item => item.GetProperty("slug").GetString()!)
            .ToArray();
        Assert.Equal(
            new[]
            {
                DepartmentSeedData.ItSolutionsSlug,
                DepartmentSeedData.EventCoordinationSlug,
                DepartmentSeedData.MarketingSlug,
            },
            slugs);
        Assert.DoesNotContain(DepartmentSeedData.UnpublishedSlug, slugs);
    }

    [Fact]
    public async Task Departments_endpoint_returns_empty_array_when_no_published_rows_exist()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        await using (var scope = harness.Factory.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
            await dbContext.Set<Department>().ExecuteDeleteAsync();
        }

        using var response = await harness.Client.GetAsync("/api/v1/departments");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var payload = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(JsonValueKind.Array, payload.ValueKind);
        Assert.Equal(0, payload.GetArrayLength());
    }

    private static void AssertSeedRow(
        Department department,
        string name,
        string slug,
        string summary,
        string description,
        bool isPublished,
        int displayOrder)
    {
        Assert.Equal(name, department.Name);
        Assert.Equal(slug, department.Slug);
        Assert.Equal(summary, department.Summary);
        Assert.Equal(description, department.Description);
        Assert.Equal(isPublished, department.IsPublished);
        Assert.Equal(displayOrder, department.DisplayOrder);
        Assert.Equal(DepartmentSeedData.SeedTimestamp, department.CreatedAt);
        Assert.Equal(DepartmentSeedData.SeedTimestamp, department.UpdatedAt);
    }
}

internal sealed class MigratedHarness : IAsyncDisposable
{
    private MigratedHarness(PostgresWebApplicationFactory factory, HttpClient client)
    {
        Factory = factory;
        Client = client;
    }

    public PostgresWebApplicationFactory Factory { get; }

    public HttpClient Client { get; }

    public static async Task<MigratedHarness> CreateAsync(string connectionString)
    {
        var factory = new PostgresWebApplicationFactory(connectionString);
        var client = factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
            });

        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        await dbContext.Database.ExecuteSqlRawAsync(
            """
            DROP SCHEMA IF EXISTS public CASCADE;
            CREATE SCHEMA public;
            """);
        await dbContext.Database.MigrateAsync();

        return new MigratedHarness(factory, client);
    }

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await Factory.DisposeAsync();
    }
}

internal sealed class PostgresWebApplicationFactory : WebApplicationFactory<Program>
{
    private readonly string _connectionString;

    public PostgresWebApplicationFactory(string connectionString)
    {
        _connectionString = connectionString;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting(
            $"ConnectionStrings:{PersistenceServiceCollectionExtensions.ConnectionStringName}",
            _connectionString);
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    [$"ConnectionStrings:{PersistenceServiceCollectionExtensions.ConnectionStringName}"] =
                        _connectionString,
                });
        });
    }
}
