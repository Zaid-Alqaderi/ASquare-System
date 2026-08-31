using A.Square.PublicApi.Modules.Departments.Domain;
using A.Square.PublicApi.Modules.Departments.Infrastructure;
using A.Square.PublicApi.Modules.Portfolio.Domain;
using A.Square.PublicApi.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.PublicApi.IntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class IncrementalMigrationPostgreSqlTests
{
    private const string PortfolioMigration = "20260815021421_AddPortfolio";
    private const string ClosureMigration = "20260815130000_HardenPublicReadBackend";
    private const string ServiceSlugsMigration = "20260815221617_AddServiceSlugs";
    private const string SubmissionFoundationMigration = "20260815221658_AddSubmissionFoundation";

    private static readonly Guid RepresentativePortfolioId =
        Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbb1");

    private static readonly Guid HistoricalTestDepartmentId =
        Guid.Parse("11111111-1111-1111-1111-111111111199");

    private static readonly Guid LegacyServiceId =
        Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaa01");

    private readonly PostgreSqlFixture _fixture;

    public IncrementalMigrationPostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Portfolio_migration_upgrades_to_latest_without_data_loss_or_seed_drift()
    {
        await using var factory = new PostgresWebApplicationFactory(_fixture.ConnectionString);
        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        await dbContext.Database.ExecuteSqlRawAsync(
            """
            DROP SCHEMA IF EXISTS public CASCADE;
            CREATE SCHEMA public;
            """);

        var migrator = dbContext.Database.GetService<IMigrator>();
        await migrator.MigrateAsync(PortfolioMigration, CancellationToken.None);

        Assert.Equal(
            new[]
            {
                "20260808175505_InitialDepartments",
                "20260812040934_AddServices",
                "20260814025043_AddCompanyContent",
                PortfolioMigration,
            },
            await ReadMigrationHistoryAsync(dbContext));
        Assert.False(await TableExistsAsync(dbContext, "career_opportunities"));
        Assert.False(await TableExistsAsync(dbContext, "opportunity_skills"));

        var departmentsBefore = await ReadApprovedDepartmentsAsync(dbContext);
        Assert.Equal(3, departmentsBefore.Count);
        Assert.Equal(4, await dbContext.Set<Department>().CountAsync(CancellationToken.None));
        Assert.True(await dbContext.Set<Department>()
            .AnyAsync(
                department => department.Id == HistoricalTestDepartmentId,
                CancellationToken.None));
        Assert.Equal(0, await dbContext.Set<PortfolioItem>().CountAsync(CancellationToken.None));

        dbContext.Set<PortfolioItem>().Add(
            new PortfolioItem
            {
                Id = RepresentativePortfolioId,
                DepartmentId = DepartmentSeedData.ItSolutionsId,
                Title = "Representative Pre-Careers Portfolio Item",
                Summary = "Approved representative data for incremental migration proof.",
                Details = "This row must survive the Careers and closure migrations unchanged.",
                ExternalUrl = "https://example.com/representative",
                CompletedOn = new DateOnly(2026, 8, 1),
                IsFeatured = true,
                IsPublished = true,
                DisplayOrder = 7,
                CreatedAt = DepartmentSeedData.SeedTimestamp,
                UpdatedAt = DepartmentSeedData.SeedTimestamp,
            });
        await dbContext.SaveChangesAsync(CancellationToken.None);

        await migrator.MigrateAsync(targetMigration: null, CancellationToken.None);
        dbContext.ChangeTracker.Clear();

        Assert.Equal(
            new[]
            {
                "20260808175505_InitialDepartments",
                "20260812040934_AddServices",
                "20260814025043_AddCompanyContent",
                PortfolioMigration,
                "20260815120000_AddCareers",
                ClosureMigration,
                ServiceSlugsMigration,
                SubmissionFoundationMigration,
                "20260826194735_AddContentSourceOfTruthFoundation",
                "20260826200109_ApplyRedesignedContentBaseline",
                "20260831024024_AddCareerOpportunityAudit",
            },
            await ReadMigrationHistoryAsync(dbContext));

        Assert.True(await TableExistsAsync(dbContext, "career_opportunities"));
        Assert.True(await TableExistsAsync(dbContext, "opportunity_skills"));
        Assert.True(await TableExistsAsync(dbContext, "services"));
        Assert.True(await ColumnExistsAsync(dbContext, "services", "slug"));
        Assert.True(await TableExistsAsync(dbContext, "career_applications"));
        Assert.True(await TableExistsAsync(dbContext, "cv_files"));
        Assert.True(await TableExistsAsync(dbContext, "service_requests"));
        Assert.True(await TableExistsAsync(dbContext, "service_request_attachments"));
        Assert.True(await TableExistsAsync(dbContext, "career_application_status_history"));
        Assert.True(await TableExistsAsync(dbContext, "service_request_status_history"));
        Assert.True(await TableExistsAsync(dbContext, "notification_outbox"));
        Assert.False(await TableExistsAsync(dbContext, "submissions"));

        var checkConstraints = await ReadCheckConstraintNamesAsync(dbContext);
        Assert.Contains("ck_career_opportunities_display_order_nonnegative", checkConstraints);
        Assert.Contains("ck_career_opportunities_engagement_type", checkConstraints);
        Assert.Contains("ck_career_opportunities_slug_kebab", checkConstraints);
        Assert.Contains("ck_career_opportunities_status", checkConstraints);
        Assert.Contains("ck_opportunity_skills_display_order_nonnegative", checkConstraints);
        Assert.Contains("ck_departments_slug_kebab", checkConstraints);
        Assert.Contains("ck_portfolio_items_external_url_https", checkConstraints);
        Assert.Contains("ck_contact_channels_url_scheme", checkConstraints);

        Assert.Equal(departmentsBefore, await ReadApprovedDepartmentsAsync(dbContext));
        Assert.Equal(3, await dbContext.Set<Department>().CountAsync(CancellationToken.None));
        Assert.False(await dbContext.Set<Department>()
            .AnyAsync(
                department => department.Id == HistoricalTestDepartmentId,
                CancellationToken.None));

        var portfolioItem = await dbContext.Set<PortfolioItem>()
            .AsNoTracking()
            .SingleAsync(CancellationToken.None);
        Assert.Equal(RepresentativePortfolioId, portfolioItem.Id);
        Assert.Equal(DepartmentSeedData.ItSolutionsId, portfolioItem.DepartmentId);
        Assert.Equal("Representative Pre-Careers Portfolio Item", portfolioItem.Title);
        Assert.Equal("https://example.com/representative", portfolioItem.ExternalUrl);
        Assert.Equal(7, portfolioItem.DisplayOrder);

        Assert.Equal(0, await CountRowsAsync(dbContext, "portfolio_media"));
        Assert.Equal(0, await CountRowsAsync(dbContext, "career_opportunities"));
        Assert.Equal(0, await CountRowsAsync(dbContext, "opportunity_skills"));
    }

    [Fact]
    public async Task Closure_migration_upgrades_through_slug_and_submissions_with_legacy_service_backfill()
    {
        await using var factory = new PostgresWebApplicationFactory(_fixture.ConnectionString);
        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        await dbContext.Database.ExecuteSqlRawAsync(
            """
            DROP SCHEMA IF EXISTS public CASCADE;
            CREATE SCHEMA public;
            """);

        var migrator = dbContext.Database.GetService<IMigrator>();
        await migrator.MigrateAsync(ClosureMigration, CancellationToken.None);

        Assert.Equal(
            new[]
            {
                "20260808175505_InitialDepartments",
                "20260812040934_AddServices",
                "20260814025043_AddCompanyContent",
                PortfolioMigration,
                "20260815120000_AddCareers",
                ClosureMigration,
            },
            await ReadMigrationHistoryAsync(dbContext));
        Assert.False(await ColumnExistsAsync(dbContext, "services", "slug"));
        Assert.False(await TableExistsAsync(dbContext, "service_requests"));

        var seededServicesBefore = await ReadSeededServiceSnapshotsWithoutSlugAsync(dbContext);
        Assert.Equal(18, seededServicesBefore.Count);

        await dbContext.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO services (
                id,
                department_id,
                title,
                description,
                is_published,
                display_order,
                created_at,
                updated_at)
            VALUES (
                {0},
                {1},
                'Legacy Pre-Slug Service',
                'Inserted before AddServiceSlugs for backfill proof.',
                TRUE,
                99,
                {2},
                {2});
            """,
            LegacyServiceId,
            DepartmentSeedData.ItSolutionsId,
            DepartmentSeedData.SeedTimestamp);

        await migrator.MigrateAsync("20260826194735_AddContentSourceOfTruthFoundation", CancellationToken.None);
        dbContext.ChangeTracker.Clear();

        Assert.Equal(
            new[]
            {
                "20260808175505_InitialDepartments",
                "20260812040934_AddServices",
                "20260814025043_AddCompanyContent",
                PortfolioMigration,
                "20260815120000_AddCareers",
                ClosureMigration,
                ServiceSlugsMigration,
                SubmissionFoundationMigration,
                "20260826194735_AddContentSourceOfTruthFoundation",
            },
            await ReadMigrationHistoryAsync(dbContext));

        Assert.True(await ColumnExistsAsync(dbContext, "services", "slug"));
        Assert.True(await TableExistsAsync(dbContext, "career_applications"));
        Assert.True(await TableExistsAsync(dbContext, "service_requests"));
        Assert.True(await TableExistsAsync(dbContext, "notification_outbox"));
        Assert.False(await TableExistsAsync(dbContext, "submissions"));

        var expectedLegacySlug = $"legacy-{LegacyServiceId:N}".ToLowerInvariant();
        var legacyService = await dbContext.Set<Service>()
            .AsNoTracking()
            .SingleAsync(service => service.Id == LegacyServiceId, CancellationToken.None);
        Assert.Equal(expectedLegacySlug, legacyService.Slug);
        Assert.Equal(DepartmentSeedData.ItSolutionsId, legacyService.DepartmentId);
        Assert.Equal("Legacy Pre-Slug Service", legacyService.Title);

        var seededServicesAfter = await dbContext.Set<Service>()
            .AsNoTracking()
            .Where(service => service.Id != LegacyServiceId)
            .OrderBy(service => service.Id)
            .Select(service => new ServiceSnapshot(
                service.Id,
                service.DepartmentId,
                service.Title,
                service.Description,
                service.IsPublished,
                service.DisplayOrder,
                service.Slug))
            .ToListAsync(CancellationToken.None);

        Assert.Equal(18, seededServicesAfter.Count);
        Assert.Equal(
            seededServicesBefore.Select(service => (service.Id, service.DepartmentId, service.Title, service.Description)),
            seededServicesAfter.Select(service => (service.Id, service.DepartmentId, service.Title, service.Description)));
        Assert.All(seededServicesAfter, service => Assert.False(service.Slug.StartsWith("legacy-", StringComparison.Ordinal)));
        Assert.Equal(19, await dbContext.Set<Service>().CountAsync(CancellationToken.None));
        Assert.Equal(3, await dbContext.Set<Department>().CountAsync(CancellationToken.None));
    }

    private static async Task<List<string>> ReadMigrationHistoryAsync(
        PublicWebsiteDbContext dbContext)
    {
        await dbContext.Database.OpenConnectionAsync(CancellationToken.None);
        await using var command = dbContext.Database.GetDbConnection().CreateCommand();
        command.CommandText =
            """
            SELECT "MigrationId"
            FROM "__EFMigrationsHistory"
            ORDER BY "MigrationId";
            """;

        var migrations = new List<string>();
        await using var reader = await command.ExecuteReaderAsync(CancellationToken.None);
        while (await reader.ReadAsync(CancellationToken.None))
        {
            migrations.Add(reader.GetString(0));
        }

        return migrations;
    }

    private static async Task<List<DepartmentSnapshot>> ReadApprovedDepartmentsAsync(
        PublicWebsiteDbContext dbContext) =>
        await dbContext.Set<Department>()
            .AsNoTracking()
            .Where(department => department.Id == DepartmentSeedData.ItSolutionsId
                || department.Id == DepartmentSeedData.EventCoordinationId
                || department.Id == DepartmentSeedData.MarketingId)
            .OrderBy(department => department.Id)
            .Select(department => new DepartmentSnapshot(
                department.Id,
                department.Name,
                department.Slug,
                department.Summary,
                department.Description,
                department.IsPublished,
                department.DisplayOrder,
                department.CreatedAt,
                department.UpdatedAt))
            .ToListAsync(CancellationToken.None);

    private static async Task<List<ServiceSnapshotWithoutSlug>> ReadSeededServiceSnapshotsWithoutSlugAsync(
        PublicWebsiteDbContext dbContext)
    {
        await dbContext.Database.OpenConnectionAsync(CancellationToken.None);
        await using var command = dbContext.Database.GetDbConnection().CreateCommand();
        command.CommandText =
            """
            SELECT id, department_id, title, description, is_published, display_order
            FROM services
            ORDER BY id;
            """;

        var services = new List<ServiceSnapshotWithoutSlug>();
        await using var reader = await command.ExecuteReaderAsync(CancellationToken.None);
        while (await reader.ReadAsync(CancellationToken.None))
        {
            services.Add(
                new ServiceSnapshotWithoutSlug(
                    reader.GetGuid(0),
                    reader.GetGuid(1),
                    reader.GetString(2),
                    reader.GetString(3),
                    reader.GetBoolean(4),
                    reader.GetInt32(5)));
        }

        return services;
    }

    private static async Task<bool> TableExistsAsync(
        PublicWebsiteDbContext dbContext,
        string tableName)
    {
        await dbContext.Database.OpenConnectionAsync(CancellationToken.None);
        await using var command = dbContext.Database.GetDbConnection().CreateCommand();
        command.CommandText = "SELECT to_regclass(@table_name) IS NOT NULL;";
        var parameter = command.CreateParameter();
        parameter.ParameterName = "table_name";
        parameter.Value = $"public.{tableName}";
        command.Parameters.Add(parameter);
        return (bool)(await command.ExecuteScalarAsync(CancellationToken.None))!;
    }

    private static async Task<bool> ColumnExistsAsync(
        PublicWebsiteDbContext dbContext,
        string tableName,
        string columnName)
    {
        await dbContext.Database.OpenConnectionAsync(CancellationToken.None);
        await using var command = dbContext.Database.GetDbConnection().CreateCommand();
        command.CommandText =
            """
            SELECT EXISTS (
                SELECT 1
                FROM information_schema.columns
                WHERE table_schema = 'public'
                  AND table_name = @table_name
                  AND column_name = @column_name);
            """;
        var tableParameter = command.CreateParameter();
        tableParameter.ParameterName = "table_name";
        tableParameter.Value = tableName;
        command.Parameters.Add(tableParameter);
        var columnParameter = command.CreateParameter();
        columnParameter.ParameterName = "column_name";
        columnParameter.Value = columnName;
        command.Parameters.Add(columnParameter);
        return (bool)(await command.ExecuteScalarAsync(CancellationToken.None))!;
    }

    private static async Task<HashSet<string>> ReadCheckConstraintNamesAsync(
        PublicWebsiteDbContext dbContext)
    {
        await dbContext.Database.OpenConnectionAsync(CancellationToken.None);
        await using var command = dbContext.Database.GetDbConnection().CreateCommand();
        command.CommandText =
            """
            SELECT conname
            FROM pg_constraint
            WHERE contype = 'c'
              AND connamespace = 'public'::regnamespace;
            """;

        var constraints = new HashSet<string>(StringComparer.Ordinal);
        await using var reader = await command.ExecuteReaderAsync(CancellationToken.None);
        while (await reader.ReadAsync(CancellationToken.None))
        {
            constraints.Add(reader.GetString(0));
        }

        return constraints;
    }

    private static async Task<long> CountRowsAsync(
        PublicWebsiteDbContext dbContext,
        string tableName)
    {
        await dbContext.Database.OpenConnectionAsync(CancellationToken.None);
        await using var command = dbContext.Database.GetDbConnection().CreateCommand();
        command.CommandText = tableName switch
        {
            "portfolio_media" => "SELECT COUNT(*) FROM portfolio_media;",
            "career_opportunities" => "SELECT COUNT(*) FROM career_opportunities;",
            "opportunity_skills" => "SELECT COUNT(*) FROM opportunity_skills;",
            _ => throw new ArgumentOutOfRangeException(nameof(tableName)),
        };
        return (long)(await command.ExecuteScalarAsync(CancellationToken.None))!;
    }

    private sealed record DepartmentSnapshot(
        Guid Id,
        string Name,
        string Slug,
        string Summary,
        string Description,
        bool IsPublished,
        int DisplayOrder,
        DateTimeOffset CreatedAt,
        DateTimeOffset UpdatedAt);

    private sealed record ServiceSnapshotWithoutSlug(
        Guid Id,
        Guid DepartmentId,
        string Title,
        string Description,
        bool IsPublished,
        int DisplayOrder);

    private sealed record ServiceSnapshot(
        Guid Id,
        Guid DepartmentId,
        string Title,
        string Description,
        bool IsPublished,
        int DisplayOrder,
        string Slug);
}
