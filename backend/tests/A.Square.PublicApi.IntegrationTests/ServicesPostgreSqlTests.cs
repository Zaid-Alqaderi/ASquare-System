using A.Square.PublicApi.Modules.Departments.Domain;
using A.Square.PublicApi.Modules.Departments.Infrastructure;
using A.Square.PublicApi.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.PublicApi.IntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class ServicesPostgreSqlTests
{
    private readonly PostgreSqlFixture _fixture;

    public ServicesPostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Migrations_history_includes_all_current_migrations_and_services_table_exists()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        await dbContext.Database.OpenConnectionAsync();

        await using (var historyCommand = dbContext.Database.GetDbConnection().CreateCommand())
        {
            historyCommand.CommandText =
                """
                SELECT "MigrationId"
                FROM "__EFMigrationsHistory"
                ORDER BY "MigrationId";
                """;

            var migrationIds = new List<string>();
            await using var reader = await historyCommand.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                migrationIds.Add(reader.GetString(0));
            }

            Assert.Equal(
                [
                    "20260808175505_InitialDepartments",
                    "20260812040934_AddServices",
                    "20260814025043_AddCompanyContent",
                    "20260815021421_AddPortfolio",
                    "20260815120000_AddCareers",
                    "20260815130000_HardenPublicReadBackend",
                    "20260815221617_AddServiceSlugs",
                    "20260815221658_AddSubmissionFoundation",
                    "20260826194735_AddContentSourceOfTruthFoundation",
                    "20260826200109_ApplyRedesignedContentBaseline",
                    "20260831024024_AddCareerOpportunityAudit",
                ],
                migrationIds);
        }

        await using (var tableCommand = dbContext.Database.GetDbConnection().CreateCommand())
        {
            tableCommand.CommandText =
                """
                SELECT EXISTS (
                    SELECT 1
                    FROM information_schema.tables
                    WHERE table_schema = 'public'
                      AND table_name = 'services'
                      AND table_type = 'BASE TABLE');
                """;

            var exists = Assert.IsType<bool>(await tableCommand.ExecuteScalarAsync());
            Assert.True(exists);
        }
    }

    [Fact]
    public async Task Services_table_has_exact_physical_columns_and_types()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        await dbContext.Database.OpenConnectionAsync();

        await using var command = dbContext.Database.GetDbConnection().CreateCommand();
        command.CommandText =
            """
            SELECT column_name, data_type, udt_name, character_maximum_length, is_nullable
            FROM information_schema.columns
            WHERE table_schema = 'public'
              AND table_name = 'services'
            ORDER BY ordinal_position;
            """;

        var columns = new List<(string Name, string DataType, string UdtName, int? MaxLength, string Nullable)>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            columns.Add(
                (
                    reader.GetString(0),
                    reader.GetString(1),
                    reader.GetString(2),
                    reader.IsDBNull(3) ? null : reader.GetInt32(3),
                    reader.GetString(4)));
        }

        Assert.Equal(14, columns.Count);
        // AddServiceSlugs appends slug after the historical AddServices columns.
        AssertColumn(columns[0], "id", "uuid", "uuid", maxLength: null, nullable: "NO");
        AssertColumn(columns[1], "department_id", "uuid", "uuid", maxLength: null, nullable: "NO");
        AssertColumn(columns[2], "title", "character varying", "varchar", maxLength: 160, nullable: "NO");
        AssertColumn(columns[3], "description", "text", "text", maxLength: null, nullable: "NO");
        AssertColumn(columns[4], "is_published", "boolean", "bool", maxLength: null, nullable: "NO");
        AssertColumn(columns[5], "display_order", "integer", "int4", maxLength: null, nullable: "NO");
        AssertColumn(columns[6], "created_at", "timestamp with time zone", "timestamptz", maxLength: null, nullable: "NO");
        AssertColumn(columns[7], "updated_at", "timestamp with time zone", "timestamptz", maxLength: null, nullable: "NO");
        AssertColumn(columns[8], "slug", "character varying", "varchar", maxLength: 100, nullable: "NO");
        AssertColumn(columns[9], "active_draft_revision_id", "uuid", "uuid", maxLength: null, nullable: "YES");
        AssertColumn(columns[10], "is_archived", "boolean", "bool", maxLength: null, nullable: "NO");
        AssertColumn(columns[11], "published_event_id", "uuid", "uuid", maxLength: null, nullable: "YES");
        AssertColumn(columns[12], "published_revision_id", "uuid", "uuid", maxLength: null, nullable: "YES");
        AssertColumn(columns[13], "row_version", "bigint", "int8", maxLength: null, nullable: "NO");
    }

    [Fact]
    public async Task Services_table_has_primary_key_foreign_key_restrict_check_and_composite_index()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        await dbContext.Database.OpenConnectionAsync();

        await using (var pkCommand = dbContext.Database.GetDbConnection().CreateCommand())
        {
            pkCommand.CommandText =
                """
                SELECT kcu.column_name
                FROM information_schema.table_constraints tc
                JOIN information_schema.key_column_usage kcu
                  ON tc.constraint_name = kcu.constraint_name
                 AND tc.table_schema = kcu.table_schema
                WHERE tc.table_schema = 'public'
                  AND tc.table_name = 'services'
                  AND tc.constraint_type = 'PRIMARY KEY'
                ORDER BY kcu.ordinal_position;
                """;

            var pkColumns = new List<string>();
            await using var reader = await pkCommand.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                pkColumns.Add(reader.GetString(0));
            }

            Assert.Equal(["id"], pkColumns);
        }

        await using (var fkCommand = dbContext.Database.GetDbConnection().CreateCommand())
        {
            fkCommand.CommandText =
                """
                SELECT
                    kcu.column_name,
                    ccu.table_name AS foreign_table_name,
                    ccu.column_name AS foreign_column_name,
                    rc.delete_rule
                FROM information_schema.table_constraints tc
                JOIN information_schema.key_column_usage kcu
                  ON tc.constraint_name = kcu.constraint_name
                 AND tc.table_schema = kcu.table_schema
                JOIN information_schema.constraint_column_usage ccu
                  ON ccu.constraint_name = tc.constraint_name
                 AND ccu.table_schema = tc.table_schema
                JOIN information_schema.referential_constraints rc
                  ON rc.constraint_name = tc.constraint_name
                 AND rc.constraint_schema = tc.table_schema
                WHERE tc.table_schema = 'public'
                  AND tc.table_name = 'services'
                  AND tc.constraint_type = 'FOREIGN KEY';
                """;

            var foreignKeys = new List<(string Column, string PrincipalTable, string PrincipalColumn, string DeleteRule)>();
            await using var reader = await fkCommand.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                foreignKeys.Add(
                    (reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3)));
            }

            Assert.Contains(
                foreignKeys,
                foreignKey =>
                    foreignKey.Column == "department_id"
                    && foreignKey.PrincipalTable == "departments"
                    && foreignKey.PrincipalColumn == "id"
                    && foreignKey.DeleteRule == "RESTRICT");
            Assert.All(foreignKeys, foreignKey => Assert.Equal("RESTRICT", foreignKey.DeleteRule));
        }

        await using (var checkCommand = dbContext.Database.GetDbConnection().CreateCommand())
        {
            checkCommand.CommandText =
                """
                SELECT conname, pg_get_constraintdef(oid)
                FROM pg_constraint
                WHERE conrelid = 'public.services'::regclass
                  AND contype = 'c'
                ORDER BY conname;
                """;

            var checks = new Dictionary<string, string>(StringComparer.Ordinal);
            await using var reader = await checkCommand.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                checks.Add(reader.GetString(0), reader.GetString(1));
            }

            Assert.Equal(3, checks.Count);
            Assert.True(checks.TryGetValue("ck_services_display_order_nonnegative", out var displayOrderCheck));
            Assert.Contains("display_order >= 0", displayOrderCheck, StringComparison.Ordinal);
            Assert.True(checks.TryGetValue("ck_services_slug_kebab", out var slugCheck));
            Assert.Contains("slug", slugCheck, StringComparison.Ordinal);
            Assert.True(checks.TryGetValue("ck_services_published_pointers_paired", out var pairedCheck));
            Assert.Contains("published_revision_id", pairedCheck, StringComparison.Ordinal);
        }

        await using (var alternateKeyCommand = dbContext.Database.GetDbConnection().CreateCommand())
        {
            alternateKeyCommand.CommandText =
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

            var alternateKeyColumns = new List<string>();
            await using var reader = await alternateKeyCommand.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                alternateKeyColumns.Add(reader.GetString(0));
            }

            Assert.Equal(["id", "department_id"], alternateKeyColumns);
        }

        await using (var uniqueIndexCommand = dbContext.Database.GetDbConnection().CreateCommand())
        {
            uniqueIndexCommand.CommandText =
                """
                SELECT indexname, indexdef
                FROM pg_indexes
                WHERE schemaname = 'public'
                  AND tablename = 'services'
                  AND indexname = 'ux_services_department_id_slug';
                """;

            await using var reader = await uniqueIndexCommand.ExecuteReaderAsync();
            Assert.True(await reader.ReadAsync());
            Assert.Equal("ux_services_department_id_slug", reader.GetString(0));
            var uniqueIndexDef = reader.GetString(1);
            Assert.Contains("UNIQUE", uniqueIndexDef, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("department_id", uniqueIndexDef, StringComparison.Ordinal);
            Assert.Contains("slug", uniqueIndexDef, StringComparison.Ordinal);
            Assert.False(await reader.ReadAsync());
        }

        await using (var indexCommand = dbContext.Database.GetDbConnection().CreateCommand())
        {
            indexCommand.CommandText =
                """
                SELECT indexname, indexdef
                FROM pg_indexes
                WHERE schemaname = 'public'
                  AND tablename = 'services'
                  AND indexname = 'ix_services_department_id_is_published_display_order';
                """;

            await using var reader = await indexCommand.ExecuteReaderAsync();
            Assert.True(await reader.ReadAsync());
            Assert.Equal("ix_services_department_id_is_published_display_order", reader.GetString(0));
            var indexDef = reader.GetString(1);
            Assert.Contains("department_id", indexDef, StringComparison.Ordinal);
            Assert.Contains("is_published", indexDef, StringComparison.Ordinal);
            Assert.Contains("display_order", indexDef, StringComparison.Ordinal);
            Assert.False(await reader.ReadAsync());
        }
    }

    [Fact]
    public async Task AddServices_migration_inserts_exact_approved_production_seed_rows()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();

        var services = await dbContext.Set<Service>()
            .AsNoTracking()
            .OrderBy(service => service.DepartmentId)
            .ThenBy(service => service.DisplayOrder)
            .ToListAsync();

        Assert.Equal(18, services.Count);
        Assert.Equal(6, services.Count(service => service.DepartmentId == DepartmentSeedData.ItSolutionsId));
        Assert.Equal(6, services.Count(service => service.DepartmentId == DepartmentSeedData.EventCoordinationId));
        Assert.Equal(6, services.Count(service => service.DepartmentId == DepartmentSeedData.MarketingId));
        Assert.All(services, service => Assert.True(service.IsPublished));
        Assert.Equal(18, services.Select(service => service.Id).Distinct().Count());

        Assert.Equal(
            [
                ServiceSeedData.WebAndMobileDevelopmentId,
                ServiceSeedData.SoftwareEngineeringId,
                ServiceSeedData.UiUxAndProductDesignId,
                ServiceSeedData.TechnicalSolutionsId,
                ServiceSeedData.DigitalTransformationId,
                ServiceSeedData.SecurityAndCodeAuditsId,
                ServiceSeedData.CorporateAndCampusEventsId,
                ServiceSeedData.ConferencesAndExposId,
                ServiceSeedData.WorkshopsAndMasterclassesId,
                ServiceSeedData.LaunchEventsAndUnveilingsId,
                ServiceSeedData.EventCoordinationAndLogisticsId,
                ServiceSeedData.StageAndExperientialBrandingId,
                ServiceSeedData.DigitalGrowthAndCampaignsId,
                ServiceSeedData.SocialMediaManagementId,
                ServiceSeedData.BrandingAndMediaIdentityId,
                ServiceSeedData.ContentCreationAndCopywritingId,
                ServiceSeedData.BusinessAndMarketResearchId,
                ServiceSeedData.PrAndBrandActivationsId,
            ],
            services.Select(service => service.Id).ToArray());

        AssertService(
            services[0],
            ServiceSeedData.WebAndMobileDevelopmentId,
            DepartmentSeedData.ItSolutionsId,
            ServiceSeedData.WebAndMobileDevelopmentSlug,
            ServiceSeedData.WebAndMobileDevelopmentTitle,
            ServiceSeedData.WebAndMobileDevelopmentDescription,
            displayOrder: 1);
        AssertService(
            services[1],
            ServiceSeedData.SoftwareEngineeringId,
            DepartmentSeedData.ItSolutionsId,
            ServiceSeedData.SoftwareEngineeringSlug,
            ServiceSeedData.SoftwareEngineeringTitle,
            ServiceSeedData.SoftwareEngineeringDescription,
            displayOrder: 2);
        AssertService(
            services[2],
            ServiceSeedData.UiUxAndProductDesignId,
            DepartmentSeedData.ItSolutionsId,
            ServiceSeedData.UiUxAndProductDesignSlug,
            ServiceSeedData.UiUxAndProductDesignTitle,
            ServiceSeedData.UiUxAndProductDesignDescription,
            displayOrder: 3);
        AssertService(
            services[3],
            ServiceSeedData.TechnicalSolutionsId,
            DepartmentSeedData.ItSolutionsId,
            ServiceSeedData.TechnicalSolutionsSlug,
            ServiceSeedData.TechnicalSolutionsTitle,
            ServiceSeedData.TechnicalSolutionsDescription,
            displayOrder: 4);
        AssertService(
            services[4],
            ServiceSeedData.DigitalTransformationId,
            DepartmentSeedData.ItSolutionsId,
            ServiceSeedData.DigitalTransformationSlug,
            ServiceSeedData.DigitalTransformationTitle,
            ServiceSeedData.DigitalTransformationDescription,
            displayOrder: 5);
        AssertService(
            services[5],
            ServiceSeedData.SecurityAndCodeAuditsId,
            DepartmentSeedData.ItSolutionsId,
            ServiceSeedData.SecurityAndCodeAuditsSlug,
            ServiceSeedData.SecurityAndCodeAuditsTitle,
            ServiceSeedData.SecurityAndCodeAuditsDescription,
            displayOrder: 6);
        AssertService(
            services[6],
            ServiceSeedData.CorporateAndCampusEventsId,
            DepartmentSeedData.EventCoordinationId,
            ServiceSeedData.CorporateAndCampusEventsSlug,
            ServiceSeedData.CorporateAndCampusEventsTitle,
            ServiceSeedData.CorporateAndCampusEventsDescription,
            displayOrder: 1);
        AssertService(
            services[7],
            ServiceSeedData.ConferencesAndExposId,
            DepartmentSeedData.EventCoordinationId,
            ServiceSeedData.ConferencesAndExposSlug,
            ServiceSeedData.ConferencesAndExposTitle,
            ServiceSeedData.ConferencesAndExposDescription,
            displayOrder: 2);
        AssertService(
            services[8],
            ServiceSeedData.WorkshopsAndMasterclassesId,
            DepartmentSeedData.EventCoordinationId,
            ServiceSeedData.WorkshopsAndMasterclassesSlug,
            ServiceSeedData.WorkshopsAndMasterclassesTitle,
            ServiceSeedData.WorkshopsAndMasterclassesDescription,
            displayOrder: 3);
        AssertService(
            services[9],
            ServiceSeedData.LaunchEventsAndUnveilingsId,
            DepartmentSeedData.EventCoordinationId,
            ServiceSeedData.LaunchEventsAndUnveilingsSlug,
            ServiceSeedData.LaunchEventsAndUnveilingsTitle,
            ServiceSeedData.LaunchEventsAndUnveilingsDescription,
            displayOrder: 4);
        AssertService(
            services[10],
            ServiceSeedData.EventCoordinationAndLogisticsId,
            DepartmentSeedData.EventCoordinationId,
            ServiceSeedData.EventCoordinationAndLogisticsSlug,
            ServiceSeedData.EventCoordinationAndLogisticsTitle,
            ServiceSeedData.EventCoordinationAndLogisticsDescription,
            displayOrder: 5);
        AssertService(
            services[11],
            ServiceSeedData.StageAndExperientialBrandingId,
            DepartmentSeedData.EventCoordinationId,
            ServiceSeedData.StageAndExperientialBrandingSlug,
            ServiceSeedData.StageAndExperientialBrandingTitle,
            ServiceSeedData.StageAndExperientialBrandingDescription,
            displayOrder: 6);
        AssertService(
            services[12],
            ServiceSeedData.DigitalGrowthAndCampaignsId,
            DepartmentSeedData.MarketingId,
            ServiceSeedData.DigitalGrowthAndCampaignsSlug,
            ServiceSeedData.DigitalGrowthAndCampaignsTitle,
            ServiceSeedData.DigitalGrowthAndCampaignsDescription,
            displayOrder: 1);
        AssertService(
            services[13],
            ServiceSeedData.SocialMediaManagementId,
            DepartmentSeedData.MarketingId,
            ServiceSeedData.SocialMediaManagementSlug,
            ServiceSeedData.SocialMediaManagementTitle,
            ServiceSeedData.SocialMediaManagementDescription,
            displayOrder: 2);
        AssertService(
            services[14],
            ServiceSeedData.BrandingAndMediaIdentityId,
            DepartmentSeedData.MarketingId,
            ServiceSeedData.BrandingAndMediaIdentitySlug,
            ServiceSeedData.BrandingAndMediaIdentityTitle,
            ServiceSeedData.BrandingAndMediaIdentityDescription,
            displayOrder: 3);
        AssertService(
            services[15],
            ServiceSeedData.ContentCreationAndCopywritingId,
            DepartmentSeedData.MarketingId,
            ServiceSeedData.ContentCreationAndCopywritingSlug,
            ServiceSeedData.ContentCreationAndCopywritingTitle,
            ServiceSeedData.ContentCreationAndCopywritingDescription,
            displayOrder: 4);
        AssertService(
            services[16],
            ServiceSeedData.BusinessAndMarketResearchId,
            DepartmentSeedData.MarketingId,
            ServiceSeedData.BusinessAndMarketResearchSlug,
            ServiceSeedData.BusinessAndMarketResearchTitle,
            ServiceSeedData.BusinessAndMarketResearchDescription,
            displayOrder: 5);
        AssertService(
            services[17],
            ServiceSeedData.PrAndBrandActivationsId,
            DepartmentSeedData.MarketingId,
            ServiceSeedData.PrAndBrandActivationsSlug,
            ServiceSeedData.PrAndBrandActivationsTitle,
            ServiceSeedData.PrAndBrandActivationsDescription,
            displayOrder: 6);

        Assert.DoesNotContain(services, service => service.Title == "Next.js & Frontend Tech");
        Assert.DoesNotContain(services, service => service.Title == "Cloud Infrastructure");
        Assert.DoesNotContain(services, service => service.Title == "System Security & Audits");

        foreach (var departmentId in new[]
                 {
                     DepartmentSeedData.ItSolutionsId,
                     DepartmentSeedData.EventCoordinationId,
                     DepartmentSeedData.MarketingId,
                 })
        {
            Assert.Equal(
                [1, 2, 3, 4, 5, 6],
                services
                    .Where(service => service.DepartmentId == departmentId)
                    .Select(service => service.DisplayOrder)
                    .ToArray());
        }
    }

    [Fact]
    public async Task Inserting_service_with_nonexistent_department_id_fails()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();

        dbContext.Set<Service>().Add(
            new Service
            {
                Id = Guid.Parse("33333333-3333-3333-3333-333333333301"),
                DepartmentId = Guid.Parse("33333333-3333-3333-3333-333333333399"),
                Slug = "legacy-33333333333333333333333333333301",
                Title = "Temporary orphan service",
                Description = "Must fail foreign-key validation.",
                IsPublished = true,
                DisplayOrder = 1,
                CreatedAt = DepartmentSeedData.SeedTimestamp,
                UpdatedAt = DepartmentSeedData.SeedTimestamp,
            });

        var exception = await Assert.ThrowsAsync<DbUpdateException>(() => dbContext.SaveChangesAsync());
        Assert.NotNull(exception.InnerException);
        Assert.Contains("department_id", exception.InnerException.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Inserting_service_with_negative_display_order_fails()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();

        dbContext.Set<Service>().Add(
            new Service
            {
                Id = Guid.Parse("33333333-3333-3333-3333-333333333302"),
                DepartmentId = DepartmentSeedData.ItSolutionsId,
                Slug = "legacy-33333333333333333333333333333302",
                Title = "Temporary negative-order service",
                Description = "Must fail display_order check constraint.",
                IsPublished = true,
                DisplayOrder = -1,
                CreatedAt = DepartmentSeedData.SeedTimestamp,
                UpdatedAt = DepartmentSeedData.SeedTimestamp,
            });

        var exception = await Assert.ThrowsAsync<DbUpdateException>(() => dbContext.SaveChangesAsync());
        Assert.NotNull(exception.InnerException);
        Assert.Contains(
            "ck_services_display_order_nonnegative",
            exception.InnerException.Message,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task Deleting_department_referenced_by_service_fails_with_restrict()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();

        var exception = await Assert.ThrowsAnyAsync<Exception>(async () =>
        {
            await dbContext.Set<Department>()
                .Where(department => department.Id == DepartmentSeedData.ItSolutionsId)
                .ExecuteDeleteAsync();
        });

        Assert.Contains("RESTRICT", exception.ToString(), StringComparison.Ordinal);
        Assert.Equal(18, await dbContext.Set<Service>().CountAsync());
        Assert.Equal(3, await dbContext.Set<Department>().CountAsync());
    }

    private static void AssertColumn(
        (string Name, string DataType, string UdtName, int? MaxLength, string Nullable) column,
        string name,
        string dataType,
        string udtName,
        int? maxLength,
        string nullable)
    {
        Assert.Equal(name, column.Name);
        Assert.Equal(dataType, column.DataType);
        Assert.Equal(udtName, column.UdtName);
        Assert.Equal(maxLength, column.MaxLength);
        Assert.Equal(nullable, column.Nullable);
    }

    private static void AssertService(
        Service service,
        Guid id,
        Guid departmentId,
        string slug,
        string title,
        string description,
        int displayOrder)
    {
        Assert.Equal(id, service.Id);
        Assert.Equal(departmentId, service.DepartmentId);
        Assert.Equal(slug, service.Slug);
        Assert.Equal(title, service.Title);
        Assert.Equal(description, service.Description);
        Assert.True(service.IsPublished);
        Assert.Equal(displayOrder, service.DisplayOrder);
        Assert.Equal(DepartmentSeedData.SeedTimestamp, service.CreatedAt);
        Assert.Equal(DepartmentSeedData.SeedTimestamp, service.UpdatedAt);
    }
}
