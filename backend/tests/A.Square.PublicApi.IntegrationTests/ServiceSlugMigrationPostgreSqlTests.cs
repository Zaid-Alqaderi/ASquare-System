using A.Square.PublicApi.Modules.Departments.Domain;
using A.Square.PublicApi.Modules.Departments.Infrastructure;
using A.Square.PublicApi.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.PublicApi.IntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class ServiceSlugMigrationPostgreSqlTests
{
    private const string ClosureMigration = "20260815130000_HardenPublicReadBackend";
    private const string ServiceSlugsMigration = "20260815221617_AddServiceSlugs";
    private const string SubmissionFoundationMigration = "20260815221658_AddSubmissionFoundation";

    private static readonly Guid LegacyServiceId =
        Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccc01");

    private static readonly string[] ExpectedMigrationHistory =
    [
        "20260808175505_InitialDepartments",
        "20260812040934_AddServices",
        "20260814025043_AddCompanyContent",
        "20260815021421_AddPortfolio",
        "20260815120000_AddCareers",
        ClosureMigration,
        ServiceSlugsMigration,
        SubmissionFoundationMigration,
        "20260826194735_AddContentSourceOfTruthFoundation",
        "20260826200109_ApplyRedesignedContentBaseline",
        "20260831024024_AddCareerOpportunityAudit",
    ];

    private static readonly (Guid Id, Guid DepartmentId, string Title, string Slug)[] ExpectedSeededServices =
    [
        (ServiceSeedData.WebAndMobileDevelopmentId, DepartmentSeedData.ItSolutionsId, ServiceSeedData.WebAndMobileDevelopmentTitle, ServiceSeedData.WebAndMobileDevelopmentSlug),
        (ServiceSeedData.SoftwareEngineeringId, DepartmentSeedData.ItSolutionsId, ServiceSeedData.SoftwareEngineeringTitle, ServiceSeedData.SoftwareEngineeringSlug),
        (ServiceSeedData.UiUxAndProductDesignId, DepartmentSeedData.ItSolutionsId, ServiceSeedData.UiUxAndProductDesignTitle, ServiceSeedData.UiUxAndProductDesignSlug),
        (ServiceSeedData.TechnicalSolutionsId, DepartmentSeedData.ItSolutionsId, ServiceSeedData.TechnicalSolutionsTitle, ServiceSeedData.TechnicalSolutionsSlug),
        (ServiceSeedData.DigitalTransformationId, DepartmentSeedData.ItSolutionsId, ServiceSeedData.DigitalTransformationTitle, ServiceSeedData.DigitalTransformationSlug),
        (ServiceSeedData.SecurityAndCodeAuditsId, DepartmentSeedData.ItSolutionsId, ServiceSeedData.SecurityAndCodeAuditsTitle, ServiceSeedData.SecurityAndCodeAuditsSlug),
        (ServiceSeedData.CorporateAndCampusEventsId, DepartmentSeedData.EventCoordinationId, ServiceSeedData.CorporateAndCampusEventsTitle, ServiceSeedData.CorporateAndCampusEventsSlug),
        (ServiceSeedData.ConferencesAndExposId, DepartmentSeedData.EventCoordinationId, ServiceSeedData.ConferencesAndExposTitle, ServiceSeedData.ConferencesAndExposSlug),
        (ServiceSeedData.WorkshopsAndMasterclassesId, DepartmentSeedData.EventCoordinationId, ServiceSeedData.WorkshopsAndMasterclassesTitle, ServiceSeedData.WorkshopsAndMasterclassesSlug),
        (ServiceSeedData.LaunchEventsAndUnveilingsId, DepartmentSeedData.EventCoordinationId, ServiceSeedData.LaunchEventsAndUnveilingsTitle, ServiceSeedData.LaunchEventsAndUnveilingsSlug),
        (ServiceSeedData.EventCoordinationAndLogisticsId, DepartmentSeedData.EventCoordinationId, ServiceSeedData.EventCoordinationAndLogisticsTitle, ServiceSeedData.EventCoordinationAndLogisticsSlug),
        (ServiceSeedData.StageAndExperientialBrandingId, DepartmentSeedData.EventCoordinationId, ServiceSeedData.StageAndExperientialBrandingTitle, ServiceSeedData.StageAndExperientialBrandingSlug),
        (ServiceSeedData.DigitalGrowthAndCampaignsId, DepartmentSeedData.MarketingId, ServiceSeedData.DigitalGrowthAndCampaignsTitle, ServiceSeedData.DigitalGrowthAndCampaignsSlug),
        (ServiceSeedData.SocialMediaManagementId, DepartmentSeedData.MarketingId, ServiceSeedData.SocialMediaManagementTitle, ServiceSeedData.SocialMediaManagementSlug),
        (ServiceSeedData.BrandingAndMediaIdentityId, DepartmentSeedData.MarketingId, ServiceSeedData.BrandingAndMediaIdentityTitle, ServiceSeedData.BrandingAndMediaIdentitySlug),
        (ServiceSeedData.ContentCreationAndCopywritingId, DepartmentSeedData.MarketingId, ServiceSeedData.ContentCreationAndCopywritingTitle, ServiceSeedData.ContentCreationAndCopywritingSlug),
        (ServiceSeedData.BusinessAndMarketResearchId, DepartmentSeedData.MarketingId, ServiceSeedData.BusinessAndMarketResearchTitle, ServiceSeedData.BusinessAndMarketResearchSlug),
        (ServiceSeedData.PrAndBrandActivationsId, DepartmentSeedData.MarketingId, ServiceSeedData.PrAndBrandActivationsTitle, ServiceSeedData.PrAndBrandActivationsSlug),
    ];

    private readonly PostgreSqlFixture _fixture;

    public ServiceSlugMigrationPostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Fresh_migrate_applies_all_ten_migrations_without_pending_model_changes()
    {
        await using var factory = new PostgresWebApplicationFactory(_fixture.ConnectionString);
        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        await ResetSchemaAsync(dbContext);

        await dbContext.Database.MigrateAsync(CancellationToken.None);

        Assert.Equal(ExpectedMigrationHistory, await ReadMigrationHistoryAsync(dbContext));
        Assert.Empty(await dbContext.Database.GetPendingMigrationsAsync(CancellationToken.None));
        Assert.False(dbContext.Database.HasPendingModelChanges());

        Assert.Equal(3, await dbContext.Set<Department>().CountAsync(CancellationToken.None));
        Assert.Equal(18, await dbContext.Set<Service>().CountAsync(CancellationToken.None));
        AssertCanonicalSeededServices(await ReadServicesAsync(dbContext));
    }

    [Fact]
    public async Task Incremental_migrate_backfills_legacy_service_slug_and_preserves_seed_rows()
    {
        await using var factory = new PostgresWebApplicationFactory(_fixture.ConnectionString);
        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        await ResetSchemaAsync(dbContext);

        var migrator = dbContext.Database.GetService<IMigrator>();
        await migrator.MigrateAsync(ClosureMigration, CancellationToken.None);

        Assert.False(await ColumnExistsAsync(dbContext, "services", "slug"));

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
                'Non-Seeded Legacy Service',
                'Inserted before AddServiceSlugs without a slug column.',
                TRUE,
                77,
                {2},
                {2});
            """,
            LegacyServiceId,
            DepartmentSeedData.ItSolutionsId,
            DepartmentSeedData.SeedTimestamp);

        await migrator.MigrateAsync("20260826194735_AddContentSourceOfTruthFoundation", CancellationToken.None);
        dbContext.ChangeTracker.Clear();

        Assert.Equal(
            [
                "20260808175505_InitialDepartments",
                "20260812040934_AddServices",
                "20260814025043_AddCompanyContent",
                "20260815021421_AddPortfolio",
                "20260815120000_AddCareers",
                ClosureMigration,
                ServiceSlugsMigration,
                SubmissionFoundationMigration,
                "20260826194735_AddContentSourceOfTruthFoundation",
            ],
            await ReadMigrationHistoryAsync(dbContext));
        Assert.Contains(
            "20260826200109_ApplyRedesignedContentBaseline",
            await dbContext.Database.GetPendingMigrationsAsync(CancellationToken.None));
        Assert.Contains(
            "20260831024024_AddCareerOpportunityAudit",
            await dbContext.Database.GetPendingMigrationsAsync(CancellationToken.None));

        var expectedLegacySlug = $"legacy-{LegacyServiceId:N}".ToLowerInvariant();
        var legacyService = await dbContext.Set<Service>()
            .AsNoTracking()
            .SingleAsync(service => service.Id == LegacyServiceId, CancellationToken.None);
        Assert.Equal(expectedLegacySlug, legacyService.Slug);
        Assert.Equal(DepartmentSeedData.ItSolutionsId, legacyService.DepartmentId);
        Assert.Equal("Non-Seeded Legacy Service", legacyService.Title);

        var seededServices = await dbContext.Set<Service>()
            .AsNoTracking()
            .Where(service => service.Id != LegacyServiceId)
            .OrderBy(service => service.Id)
            .ToListAsync(CancellationToken.None);
        AssertCanonicalSeededServices(seededServices);

        Assert.Equal(3, await dbContext.Set<Department>().CountAsync(CancellationToken.None));
        Assert.Equal(19, await dbContext.Set<Service>().CountAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Full_migrate_keeps_public_read_departments_and_services_readable()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();

        Assert.Equal(3, await dbContext.Set<Department>().CountAsync(CancellationToken.None));
        Assert.Equal(18, await dbContext.Set<Service>().CountAsync(CancellationToken.None));
        AssertCanonicalSeededServices(await ReadServicesAsync(dbContext));

        using var departmentsResponse = await harness.Client.GetAsync("/api/v1/departments");
        departmentsResponse.EnsureSuccessStatusCode();
        using var servicesResponse = await harness.Client.GetAsync("/api/v1/services");
        servicesResponse.EnsureSuccessStatusCode();
    }

    private static void AssertCanonicalSeededServices(IReadOnlyList<Service> services)
    {
        Assert.Equal(18, services.Count);
        Assert.Equal(
            ExpectedSeededServices.Select(service => service.Id).OrderBy(id => id).ToArray(),
            services.Select(service => service.Id).OrderBy(id => id).ToArray());

        foreach (var expected in ExpectedSeededServices)
        {
            var actual = services.Single(service => service.Id == expected.Id);
            Assert.Equal(expected.DepartmentId, actual.DepartmentId);
            Assert.Equal(expected.Title, actual.Title);
            Assert.Equal(expected.Slug, actual.Slug);
            Assert.False(actual.Slug.StartsWith("legacy-", StringComparison.Ordinal));
        }
    }

    private static async Task ResetSchemaAsync(PublicWebsiteDbContext dbContext) =>
        await dbContext.Database.ExecuteSqlRawAsync(
            """
            DROP SCHEMA IF EXISTS public CASCADE;
            CREATE SCHEMA public;
            """);

    private static async Task<List<string>> ReadMigrationHistoryAsync(PublicWebsiteDbContext dbContext)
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

    private static async Task<List<Service>> ReadServicesAsync(PublicWebsiteDbContext dbContext) =>
        await dbContext.Set<Service>()
            .AsNoTracking()
            .OrderBy(service => service.Id)
            .ToListAsync(CancellationToken.None);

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
}
