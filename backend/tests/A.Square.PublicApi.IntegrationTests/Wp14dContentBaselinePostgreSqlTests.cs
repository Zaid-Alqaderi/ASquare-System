using A.Square.PublicApi.Modules.Careers.Domain;
using A.Square.PublicApi.Modules.Departments.Domain;
using A.Square.PublicApi.Persistence;
using A.Square.PublicApi.Persistence.ContentBaseline;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;

namespace A.Square.PublicApi.IntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class Wp14dContentBaselinePostgreSqlTests
{
    public const string MigrationA = "20260826194735_AddContentSourceOfTruthFoundation";
    public const string MigrationB = "20260826200109_ApplyRedesignedContentBaseline";

    private static readonly string[] HistoricalMigrations =
    [
        "20260808175505_InitialDepartments",
        "20260812040934_AddServices",
        "20260814025043_AddCompanyContent",
        "20260815021421_AddPortfolio",
        "20260815120000_AddCareers",
        "20260815130000_HardenPublicReadBackend",
        "20260815221617_AddServiceSlugs",
        "20260815221658_AddSubmissionFoundation",
    ];

    private static readonly IReadOnlyDictionary<string, string> HistoricalMigrationSha256 =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["20260808175505_InitialDepartments.cs"] = "6d9243fa35afe5137ec347f6a4ea504735deadcd524bcb9624ecd13a8e2e7015",
            ["20260808175505_InitialDepartments.Designer.cs"] = "eadff428f7f44af1575fdb79a49beac4738b6659c92721019cf306cbfd53f40f",
            ["20260812040934_AddServices.cs"] = "bd8ae66fab893e9be6bb741df9237614aa9562bb46c28445b4eddc907af9e473",
            ["20260812040934_AddServices.Designer.cs"] = "e8a8038f9f6b9d3bd76fb4fc1d782bae1d422eba8b93a2d4685c8e92572ac692",
            ["20260814025043_AddCompanyContent.cs"] = "244a75bdd43ceb260aa8c7edb7f2c0a06d8c55c6f32e34b35224e511e4b4a4c3",
            ["20260814025043_AddCompanyContent.Designer.cs"] = "1df8308d58806f402047c49a62dad15d9e1df4a8763aad2d6cb7f8dfd7ac0bb9",
            ["20260815021421_AddPortfolio.cs"] = "4117e1c6c4d2fab36714258093606d9b9760b1a4745e77bfa0d78d88a699247b",
            ["20260815021421_AddPortfolio.Designer.cs"] = "43c47707714c52592f1bda28b4e62f8d35ddbfc31a2cd1c01d412164689229cb",
            ["20260815120000_AddCareers.cs"] = "7e9c149b1872719af41988a9820a72d135540f7affdbd560e41d9face991a9fe",
            ["20260815120000_AddCareers.Designer.cs"] = "0485f6e0bc40452841963ff737eb01662e3d88d670b7171fd9c5e34e7d753e33",
            ["20260815130000_HardenPublicReadBackend.cs"] = "26df4a032607e1d80695f41edbb18f6fb9fb6c9dd3eb3092205147a2e73887bd",
            ["20260815130000_HardenPublicReadBackend.Designer.cs"] = "2e66fec6ea2b5dc4cc0b60d336737d106ca28c189a1bdf140b43aee5d9b7f435",
            ["20260815221617_AddServiceSlugs.cs"] = "18d951361cd2da6acf0a21788e44d957593be574f6ebd815eeb254e6e4c49985",
            ["20260815221617_AddServiceSlugs.Designer.cs"] = "fcb7d4236265ac00825b42159bf04f5b273064e6711f0c5d34a9a2a58cceeabc",
            ["20260815221658_AddSubmissionFoundation.cs"] = "373131aebdceb9d8ca91127021c83f94e5060fe9728e6a160b1de55706e37424",
            ["20260815221658_AddSubmissionFoundation.Designer.cs"] = "91213a67b9abf7d544ab199204f875a0745cc24e6e7fe1527b1d0f7a975524d6",
        };

    private readonly PostgreSqlFixture _fixture;

    public Wp14dContentBaselinePostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Fresh_database_applies_eleven_migrations_with_no_pending_model()
    {
        await using var factory = new PostgresWebApplicationFactory(_fixture.ConnectionString);
        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        await ResetSchemaAsync(dbContext);
        await dbContext.Database.MigrateAsync();

        Assert.Equal(HistoricalMigrations.Concat([MigrationA, MigrationB, "20260831024024_AddCareerOpportunityAudit"]), await ReadHistoryAsync(dbContext));
        Assert.Empty(await dbContext.Database.GetPendingMigrationsAsync());
        Assert.False(dbContext.Database.HasPendingModelChanges());
        Assert.Equal(7, await CountNewRootsAsync(dbContext));
        Assert.Equal(
            RedesignedContentBaselineManifest.ComputeContentChecksumHex(),
            await ReadScalarStringAsync(dbContext, "SELECT content_checksum FROM content_baseline_applications"));
    }

    [Fact]
    public async Task Migration_A_alone_creates_schema_with_zero_new_roots()
    {
        await using var factory = new PostgresWebApplicationFactory(_fixture.ConnectionString);
        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        await ResetSchemaAsync(dbContext);
        await dbContext.Database.GetService<IMigrator>().MigrateAsync(MigrationA);

        Assert.Equal(0, await CountNewRootsAsync(dbContext));
        Assert.Equal(0, await CountAsync(dbContext, "SELECT COUNT(*) FROM company_profile_revisions"));
        Assert.Equal(0, await CountAsync(dbContext, "SELECT COUNT(*) FROM content_baseline_applications"));
        Assert.True(await TableExistsAsync(dbContext, "department_catalogs"));
        Assert.Equal("character varying", await ReadScalarStringAsync(
            dbContext,
            """
            SELECT data_type FROM information_schema.columns
            WHERE table_name = 'services' AND column_name = 'slug'
            """));
        Assert.Equal(100, await CountAsync(
            dbContext,
            """
            SELECT character_maximum_length FROM information_schema.columns
            WHERE table_name = 'services' AND column_name = 'slug'
            """));
    }

    [Fact]
    public async Task Upgrade_from_eight_migrations_applies_A_then_B()
    {
        await using var factory = new PostgresWebApplicationFactory(_fixture.ConnectionString);
        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        await ResetSchemaAsync(dbContext);
        var migrator = dbContext.Database.GetService<IMigrator>();
        await migrator.MigrateAsync("20260815221658_AddSubmissionFoundation");
        Assert.Equal(HistoricalMigrations, await ReadHistoryAsync(dbContext));

        await migrator.MigrateAsync(MigrationA);
        Assert.Equal(0, await CountNewRootsAsync(dbContext));

        await migrator.MigrateAsync(MigrationB);
        Assert.Equal(7, await CountNewRootsAsync(dbContext));
        Assert.False(dbContext.Database.HasPendingModelChanges());
    }

    [Fact]
    public async Task Second_baseline_application_is_a_no_op()
    {
        await using var factory = new PostgresWebApplicationFactory(_fixture.ConnectionString);
        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        await ResetSchemaAsync(dbContext);
        await dbContext.Database.MigrateAsync();
        await dbContext.Database.OpenConnectionAsync();
        await using (var command = dbContext.Database.GetDbConnection().CreateCommand())
        {
            command.CommandText = ApplyRedesignedContentBaselineSql.Build();
            await command.ExecuteNonQueryAsync();
        }

        Assert.Equal(1, await CountAsync(dbContext, "SELECT COUNT(*) FROM content_baseline_applications"));
        Assert.Equal(7, await CountNewRootsAsync(dbContext));
        Assert.Equal(1, await CountAsync(dbContext, "SELECT COUNT(*) FROM company_profile_revisions"));
    }

    [Theory]
    [InlineData("company-profile-missing", "DELETE FROM company_profile", "ASQ20")]
    [InlineData("company-profile-changed", "UPDATE company_profile SET name = 'Changed'", "ASQ21")]
    [InlineData("department-missing", "DELETE FROM services; DELETE FROM departments WHERE slug = 'marketing'", "ASQ30")]
    [InlineData("department-changed", "UPDATE departments SET name = 'Changed' WHERE slug = 'marketing'", "ASQ31")]
    [InlineData("service-missing", "DELETE FROM services WHERE slug = 'software-engineering'", "ASQ40")]
    [InlineData("service-changed", "UPDATE services SET title = 'Changed' WHERE slug = 'software-engineering'", "ASQ41")]
    [InlineData("service-relationship", "UPDATE services SET department_id = '11111111-1111-1111-1111-111111111103' WHERE slug = 'software-engineering'", "ASQ42")]
    [InlineData("unexpected-new-root", "INSERT INTO contact_channels (id, company_profile_id, channel_type, label, value, is_published, display_order) VALUES ('aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa1', '22222222-2222-2222-2222-222222222201', 'email', 'X', 'x@y.z', FALSE, 9)", "ASQ50")]
    [InlineData("department-unexpected", "INSERT INTO departments (id, name, slug, summary, description, is_published, display_order, created_at, updated_at) VALUES ('11111111-1111-1111-1111-111111111199', 'Extra', 'extra-legacy-department', 'Extra summary', 'Extra description', FALSE, 9, TIMESTAMPTZ '2026-01-01 00:00:00+00', TIMESTAMPTZ '2026-01-01 00:00:00+00')", "ASQ32")]
    [InlineData("service-unexpected", "INSERT INTO services (id, department_id, slug, title, description, is_published, display_order, created_at, updated_at) VALUES ('aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaa99', '11111111-1111-1111-1111-111111111101', 'extra-legacy-service', 'Extra', 'Extra', TRUE, 99, TIMESTAMPTZ '2026-01-01 00:00:00+00', TIMESTAMPTZ '2026-01-01 00:00:00+00')", "ASQ43")]
    [InlineData("company-profile-unexpected", "INSERT INTO company_profile (id, name, tagline, definition, story, mission, vision, values_json, is_published, created_at, updated_at) SELECT '22222222-2222-2222-2222-222222222299', name, tagline, definition, story, mission, vision, values_json, FALSE, created_at, updated_at FROM company_profile LIMIT 1", "ASQ22")]
    public async Task Preflight_failure_rolls_back_all_baseline_rows(string _, string mutationSql, string sqlState)
    {
        await using var factory = new PostgresWebApplicationFactory(_fixture.ConnectionString);
        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        await ResetSchemaAsync(dbContext);
        await dbContext.Database.GetService<IMigrator>().MigrateAsync(MigrationA);
        await dbContext.Database.ExecuteSqlRawAsync(mutationSql);

        var exception = await Assert.ThrowsAnyAsync<Exception>(
            () => dbContext.Database.GetService<IMigrator>().MigrateAsync(MigrationB));
        Assert.Equal(sqlState, RequirePostgres(exception).SqlState);
        await AssertBaselineAbsentAsync(dbContext);
    }

    [Fact]
    public async Task Induced_failure_after_seven_roots_rolls_back()
    {
        await using var factory = new PostgresWebApplicationFactory(_fixture.ConnectionString);
        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        await ResetSchemaAsync(dbContext);
        await dbContext.Database.GetService<IMigrator>().MigrateAsync(MigrationA);
        await dbContext.Database.ExecuteSqlRawAsync(
            """
            CREATE FUNCTION wp14d_induced_failure() RETURNS trigger
            LANGUAGE plpgsql AS $$
            BEGIN
              RAISE EXCEPTION 'WP14D induced failure' USING ERRCODE = 'ASQ99';
            END;
            $$;
            CREATE TRIGGER trg_wp14d_induced
            AFTER INSERT ON company_profile_revisions
            FOR EACH ROW EXECUTE FUNCTION wp14d_induced_failure();
            """);

        var exception = await Assert.ThrowsAnyAsync<Exception>(
            () => dbContext.Database.GetService<IMigrator>().MigrateAsync(MigrationB));
        Assert.Equal("ASQ99", RequirePostgres(exception).SqlState);
        await AssertBaselineAbsentAsync(dbContext);
    }

    [Fact]
    public async Task Baseline_content_matches_approved_redesign()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();

        Assert.Equal("A Square", await ReadScalarStringAsync(dbContext, "SELECT name FROM company_profile_revisions"));
        Assert.Equal(RedesignedContentBaselineManifest.OfficialEmail, await ReadScalarStringAsync(
            dbContext, "SELECT value FROM contact_channel_revisions WHERE channel_type = 'email'"));
        Assert.Equal(RedesignedContentBaselineManifest.InstagramHandle, await ReadScalarStringAsync(
            dbContext, "SELECT value FROM contact_channel_revisions WHERE channel_type = 'social'"));
        Assert.Equal(RedesignedContentBaselineManifest.InstagramUrl, await ReadScalarStringAsync(
            dbContext, "SELECT url FROM contact_channel_revisions WHERE channel_type = 'social'"));
        Assert.Equal(0, await CountAsync(dbContext, "SELECT COUNT(*) FROM contact_channel_revisions WHERE value LIKE '%a-square.com%' OR value LIKE '%it-department%'"));
        Assert.Equal(0, await CountAsync(dbContext, "SELECT COUNT(*) FROM contact_channels WHERE channel_type = 'address'"));
        Assert.Equal(0, await CountAsync(dbContext, "SELECT COUNT(*) FROM career_opportunities"));
        Assert.Equal(4, await CountAsync(dbContext, "SELECT COUNT(*) FROM home_content_block_revisions"));
        Assert.Equal(RedesignedContentBaselineManifest.CallToActionTitle, await ReadScalarStringAsync(
            dbContext, "SELECT title FROM home_content_block_revisions WHERE block_kind = 'CallToAction'"));
        Assert.Equal(RedesignedContentBaselineManifest.CallToActionBody, await ReadScalarStringAsync(
            dbContext, "SELECT description FROM home_content_block_revisions WHERE block_kind = 'CallToAction'"));
        Assert.Equal(RedesignedContentBaselineManifest.LeadershipParagraph, await ReadScalarStringAsync(
            dbContext, "SELECT DISTINCT leadership_paragraph FROM department_revisions"));
        Assert.Equal("it", await ReadScalarStringAsync(dbContext, "SELECT public_route_key FROM departments WHERE slug = 'it-solutions'"));
        Assert.Equal("marketing", await ReadScalarStringAsync(dbContext, "SELECT public_route_key FROM departments WHERE slug = 'marketing'"));
        Assert.Equal("event-planning", await ReadScalarStringAsync(dbContext, "SELECT public_route_key FROM departments WHERE slug = 'event-coordination'"));
        Assert.Equal(RedesignedContentBaselineManifest.EmailContactChannelId.ToString(), await ReadScalarStringAsync(
            dbContext, "SELECT id::text FROM contact_channels WHERE canonical_channel_key = 'email'"));
        Assert.Equal(0, await CountAsync(dbContext, "SELECT COUNT(*) FROM department_revisions WHERE description LIKE '%50+%' OR description LIKE '%2M+%'"));
        Assert.Equal(18, await dbContext.Set<Service>().CountAsync());
        Assert.Equal(0, await dbContext.Set<CareerOpportunity>().CountAsync());
    }

    [Fact]
    public async Task Department_catalog_order_is_it_marketing_events()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        var ordered = await ReadStringListAsync(
            dbContext,
            """
            SELECT d.public_route_key
            FROM department_catalog_entries e
            JOIN departments d ON d.id = e.department_id
            ORDER BY e.display_order
            """);
        Assert.Equal(["it", "marketing", "event-planning"], ordered);
    }

    [Fact]
    public async Task Immutable_history_update_and_delete_return_ASQ01()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();

        await AssertSqlStateAsync(dbContext, "UPDATE company_profile_revisions SET name = 'X'", "ASQ01");
        await AssertSqlStateAsync(dbContext, "DELETE FROM company_profile_revisions", "ASQ01");
        await AssertSqlStateAsync(dbContext, "UPDATE company_profile_publication_events SET actor_kind = 'Human'", "ASQ01");
        await AssertSqlStateAsync(dbContext, "DELETE FROM department_catalog_entries", "ASQ01");
        await AssertSqlStateAsync(dbContext, "UPDATE home_content_block_revisions SET title = 'X'", "ASQ01");
    }

    [Fact]
    public async Task Sha256_and_actor_checks_reject_invalid_values()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        var root = RedesignedContentBaselineManifest.CompanyProfileId;
        var revision = RedesignedContentBaselineManifest.CompanyProfileRevisionId;

        await AssertCheckFailsAsync(
            dbContext,
            InsertEventSql(Guid.NewGuid(), root, revision, "SystemBaseline", "deadbeef", null, null));
        await AssertCheckFailsAsync(
            dbContext,
            InsertEventSql(Guid.NewGuid(), root, revision, "SystemBaseline", new string('a', 63), null, null));
        await AssertCheckFailsAsync(
            dbContext,
            InsertEventSql(Guid.NewGuid(), root, revision, "SystemBaseline", new string('a', 65), null, null));
        await AssertCheckFailsAsync(
            dbContext,
            InsertEventSql(Guid.NewGuid(), root, revision, "SystemBaseline", new string('A', 64), null, null));
        await AssertCheckFailsAsync(
            dbContext,
            InsertEventSql(Guid.NewGuid(), root, revision, "SystemBaseline", new string('g', 64), null, null));
        await AssertCheckFailsAsync(
            dbContext,
            InsertEventSql(Guid.NewGuid(), root, revision, "SystemBaseline", " " + new string('a', 64), null, null));
        await AssertCheckFailsAsync(
            dbContext,
            InsertEventSql(Guid.NewGuid(), root, revision, "SystemBaseline", null, null, null));
        await AssertCheckFailsAsync(
            dbContext,
            InsertEventSql(Guid.NewGuid(), root, revision, "Human", new string('a', 64), Guid.NewGuid(), Guid.NewGuid()));
        await AssertCheckFailsAsync(
            dbContext,
            InsertEventSql(Guid.NewGuid(), root, revision, "Human", null, null, Guid.NewGuid()));
    }

    [Fact]
    public async Task Singleton_and_catalog_constraints_are_enforced()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();

        await AssertCheckFailsAsync(
            dbContext,
            "INSERT INTO department_catalogs (id, singleton_key, created_at, updated_at) VALUES ('44444444-4444-4444-4444-444444444402', 1, TIMESTAMPTZ '2026-01-01 00:00:00+00', TIMESTAMPTZ '2026-01-01 00:00:00+00')");
        await AssertCheckFailsAsync(
            dbContext,
            "INSERT INTO department_catalogs (id, singleton_key, created_at, updated_at) VALUES ('44444444-4444-4444-4444-444444444403', 2, TIMESTAMPTZ '2026-01-01 00:00:00+00', TIMESTAMPTZ '2026-01-01 00:00:00+00')");
        await AssertCheckFailsAsync(
            dbContext,
            "UPDATE departments SET public_route_key = 'nope' WHERE slug = 'marketing'");
        await AssertCheckFailsAsync(
            dbContext,
            $"""
            INSERT INTO service_catalog_entries (id, service_catalog_revision_id, department_id, service_id, display_order)
            VALUES (
              '55555555-5555-5555-5555-555555557099',
              '{RedesignedContentBaselineManifest.ItServiceCatalogRevisionId}',
              '{RedesignedContentBaselineManifest.ItDepartmentId}',
              '{RedesignedContentBaselineManifest.Services.First(service => service.DepartmentId == RedesignedContentBaselineManifest.MarketingDepartmentId).Id}',
              9)
            """);
        await AssertCheckFailsAsync(
            dbContext,
            $"""
            INSERT INTO contact_channels (id, company_profile_id, canonical_channel_key, channel_type, label, value, is_published, display_order, created_at, updated_at)
            VALUES (
              '33333333-3333-3333-3333-333333333399',
              '{RedesignedContentBaselineManifest.CompanyProfileId}',
              'email',
              'email',
              'Dup',
              'dup@a-square.org',
              FALSE,
              9,
              TIMESTAMPTZ '2026-01-01 00:00:00+00',
              TIMESTAMPTZ '2026-01-01 00:00:00+00')
            """);
    }

    [Fact]
    public async Task Cross_root_and_mismatched_pointers_fail()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        var otherRevision = RedesignedContentBaselineManifest.ItDepartmentRevisionId;
        await AssertCheckFailsAsync(
            dbContext,
            $"UPDATE company_profile SET active_draft_revision_id = '{otherRevision}'");
        await AssertCheckFailsAsync(
            dbContext,
            $"UPDATE company_profile SET published_revision_id = '{RedesignedContentBaselineManifest.CompanyProfileRevisionId}', published_event_id = '{RedesignedContentBaselineManifest.ItDepartmentEventId}'");
        await AssertCheckFailsAsync(
            dbContext,
            $"UPDATE company_profile SET published_revision_id = '{RedesignedContentBaselineManifest.CompanyProfileRevisionId}', published_event_id = NULL");
    }

    [Fact]
    public void Canonical_checksum_is_stable_lowercase_hex()
    {
        var first = RedesignedContentBaselineManifest.ComputeContentChecksumHex();
        var second = RedesignedContentBaselineManifest.ComputeContentChecksumHex();
        Assert.Equal(first, second);
        Assert.Equal(64, first.Length);
        Assert.Matches("^[0-9a-f]{64}$", first);
        Assert.Equal(
            "9ba507fe3ff7386f17c431e70f55a9dd14df281a1441318aafbc8e33ac593a03",
            first);
        Assert.Equal(
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(RedesignedContentBaselineManifest.SerializeCanonicalPayload()))).ToLowerInvariant(),
            first);
        var payload = RedesignedContentBaselineManifest.SerializeCanonicalPayload();
        Assert.Contains(
            "feature=55555555-5555-5555-5555-555555551011|11111111-1111-1111-1111-111111111101|JUST Engineering & CS Talent|__NULL__|0",
            payload,
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            "JUST Engineering & CS Talent|JUST Engineering & CS Talent|",
            payload,
            StringComparison.Ordinal);
        var previousTitleDuplicationPayload = payload;
        foreach (var department in RedesignedContentBaselineManifest.Departments)
        {
            foreach (var feature in department.Features)
            {
                previousTitleDuplicationPayload = previousTitleDuplicationPayload.Replace(
                    $"|{feature.Title}|{RedesignedContentBaselineManifest.NullMarker}|",
                    $"|{feature.Title}|{feature.Title}|",
                    StringComparison.Ordinal);
            }
        }

        var previousTitleDuplicationDigest = Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(previousTitleDuplicationPayload))).ToLowerInvariant();
        Assert.Equal(
            "22a55933cd4ca1b8bab1d001d20832a1a0c1180b9e162db8bd22b8dd9f5ca429",
            previousTitleDuplicationDigest);
        Assert.NotEqual(first, previousTitleDuplicationDigest);
        Assert.NotEqual(
            first,
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload.Replace(
                "JUST Engineering & CS Talent|__NULL__|0",
                "JUST Engineering & CS Talent|JUST Engineering & CS Talent|0",
                StringComparison.Ordinal)))).ToLowerInvariant());
    }

    [Fact]
    public async Task Migration_A_creates_nullable_department_feature_description()
    {
        await using var factory = new PostgresWebApplicationFactory(_fixture.ConnectionString);
        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        await ResetSchemaAsync(dbContext);
        await dbContext.Database.GetService<IMigrator>().MigrateAsync(MigrationA);

        Assert.Equal(
            "YES",
            await ReadScalarStringAsync(
                dbContext,
                """
                SELECT is_nullable
                FROM information_schema.columns
                WHERE table_schema = 'public'
                  AND table_name = 'department_feature_revisions'
                  AND column_name = 'description'
                """));
        Assert.Equal(
            1,
            await CountAsync(
                dbContext,
                """
                SELECT COUNT(*)
                FROM pg_constraint
                WHERE conname = 'ck_department_feature_revisions_description_nonempty'
                """));
    }

    [Fact]
    public async Task Baseline_feature_descriptions_are_null_with_exact_titles_and_orders()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();

        Assert.Equal(
            RedesignedContentBaselineManifest.Departments.Sum(department => department.Features.Length),
            await CountAsync(dbContext, "SELECT COUNT(*) FROM department_feature_revisions"));
        Assert.Equal(
            0,
            await CountAsync(dbContext, "SELECT COUNT(*) FROM department_feature_revisions WHERE description IS NOT NULL"));
        Assert.Equal(
            0,
            await CountAsync(
                dbContext,
                """
                SELECT COUNT(*)
                FROM department_feature_revisions
                WHERE description IS NOT NULL
                  AND (description !~ '[^[:space:]]' OR description = title)
                """));

        foreach (var department in RedesignedContentBaselineManifest.Departments)
        {
            var titles = await ReadStringListAsync(
                dbContext,
                $"""
                SELECT f.title
                FROM department_feature_revisions f
                WHERE f.department_revision_id = '{department.RevisionId}'
                ORDER BY f.display_order
                """);
            Assert.Equal(department.Features.Select(feature => feature.Title).ToArray(), titles);
            var orders = await ReadStringListAsync(
                dbContext,
                $"""
                SELECT f.display_order::text
                FROM department_feature_revisions f
                WHERE f.department_revision_id = '{department.RevisionId}'
                ORDER BY f.display_order
                """);
            Assert.Equal(
                department.Features.Select(feature => feature.DisplayOrder.ToString()).ToArray(),
                orders);
        }

        var checksum = RedesignedContentBaselineManifest.ComputeContentChecksumHex();
        Assert.Equal(
            checksum,
            await ReadScalarStringAsync(dbContext, "SELECT content_checksum FROM content_baseline_applications"));
        Assert.Equal(
            checksum,
            await ReadScalarStringAsync(
                dbContext,
                "SELECT DISTINCT baseline_payload_sha256 FROM company_profile_publication_events"));
    }

    [Fact]
    public async Task Optional_feature_description_accepts_null_valid_text_and_padded_visible_text()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        var revisionId = RedesignedContentBaselineManifest.ItDepartmentRevisionId;

        await dbContext.Database.OpenConnectionAsync();
        await using (var command = dbContext.Database.GetDbConnection().CreateCommand())
        {
            command.CommandText =
                $"""
                INSERT INTO department_feature_revisions (id, department_revision_id, title, description, display_order)
                VALUES (
                  '55555555-5555-5555-5555-555555551099',
                  '{revisionId}',
                  'Future approved feature',
                  NULL,
                  90)
                """;
            await command.ExecuteNonQueryAsync();
        }

        await using (var command = dbContext.Database.GetDbConnection().CreateCommand())
        {
            command.CommandText =
                $"""
                INSERT INTO department_feature_revisions (id, department_revision_id, title, description, display_order)
                VALUES (
                  '55555555-5555-5555-5555-555555551098',
                  '{revisionId}',
                  'Future feature with description',
                  'Approved non-null description body.',
                  91)
                """;
            await command.ExecuteNonQueryAsync();
        }

        await using (var command = dbContext.Database.GetDbConnection().CreateCommand())
        {
            command.CommandText =
                $"""
                INSERT INTO department_feature_revisions (id, department_revision_id, title, description, display_order)
                VALUES (
                  '55555555-5555-5555-5555-555555551094',
                  '{revisionId}',
                  'Padded visible description',
                  E'  visible body  ',
                  95)
                """;
            await command.ExecuteNonQueryAsync();
        }

        var overlength = new string('a', 4001);
        await AssertCheckFailsAsync(
            dbContext,
            $"""
            INSERT INTO department_feature_revisions (id, department_revision_id, title, description, display_order)
            VALUES (
              '55555555-5555-5555-5555-555555551095',
              '{revisionId}',
              'Overlength description rejected',
              '{overlength}',
              94)
            """);
    }

    [Theory]
    [InlineData("empty", "''")]
    [InlineData("spaces", "'   '")]
    [InlineData("tab", "E'\\t'")]
    [InlineData("line-feed", "E'\\n'")]
    [InlineData("carriage-return", "E'\\r'")]
    [InlineData("crlf", "E'\\r\\n'")]
    [InlineData("mixed-whitespace", "E' \\t\\n\\r '")]
    public async Task Optional_feature_description_rejects_whitespace_only_values(string caseName, string sqlLiteral)
    {
        _ = caseName;
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        var id = Guid.NewGuid();
        await AssertCheckFailsAsync(
            dbContext,
            $"""
            INSERT INTO department_feature_revisions (id, department_revision_id, title, description, display_order)
            VALUES (
              '{id}',
              '{RedesignedContentBaselineManifest.ItDepartmentRevisionId}',
              'Whitespace-only description rejected',
              {sqlLiteral},
              96)
            """);
    }

    [Fact]
    public void Historical_migrations_are_byte_for_byte_unchanged()
    {
        var backend = FindBackendDirectory();
        var migrationsDirectory = Path.Combine(backend, "src", "A.Square.PublicApi.Persistence", "Migrations");
        foreach (var migration in HistoricalMigrations)
        {
            foreach (var suffix in new[] { ".cs", ".Designer.cs" })
            {
                var fileName = migration + suffix;
                var actual = Convert.ToHexString(
                    SHA256.HashData(File.ReadAllBytes(Path.Combine(migrationsDirectory, fileName))))
                    .ToLowerInvariant();
                Assert.Equal(HistoricalMigrationSha256[fileName], actual);
            }
        }

        var migrationA = File.ReadAllText(
            Path.Combine(migrationsDirectory, MigrationA + ".cs"));
        Assert.DoesNotContain("DeleteData", migrationA, StringComparison.Ordinal);
        Assert.DoesNotContain("suppressTransaction", migrationA, StringComparison.Ordinal);
        Assert.DoesNotContain("char(64)", migrationA, StringComparison.Ordinal);
        var migrationB = File.ReadAllText(
            Path.Combine(migrationsDirectory, MigrationB + ".cs"));
        Assert.DoesNotContain("suppressTransaction", migrationB, StringComparison.Ordinal);
        Assert.Contains("USING ERRCODE = 'ASQ01'", File.ReadAllText(
            Path.Combine(migrationsDirectory, "20260826194735_AddContentSourceOfTruthFoundation.cs")));
    }

    [Fact]
    public async Task Baseline_creates_four_root_tables_and_seven_roots()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        Assert.Equal(2, await CountAsync(dbContext, "SELECT COUNT(*) FROM contact_channels"));
        Assert.Equal(1, await CountAsync(dbContext, "SELECT COUNT(*) FROM department_catalogs"));
        Assert.Equal(3, await CountAsync(dbContext, "SELECT COUNT(*) FROM service_catalogs"));
        Assert.Equal(1, await CountAsync(dbContext, "SELECT COUNT(*) FROM contact_catalogs"));
        Assert.Equal(7, await CountNewRootsAsync(dbContext));
        Assert.Equal(
            RedesignedContentBaselineManifest.EmailContactChannelId.ToString(),
            await ReadScalarStringAsync(dbContext, "SELECT id::text FROM contact_channels WHERE canonical_channel_key = 'email'"));
        Assert.Equal(
            RedesignedContentBaselineManifest.InstagramContactChannelId.ToString(),
            await ReadScalarStringAsync(dbContext, "SELECT id::text FROM contact_channels WHERE canonical_channel_key = 'instagram'"));
        Assert.Equal(
            RedesignedContentBaselineManifest.DepartmentCatalogId.ToString(),
            await ReadScalarStringAsync(dbContext, "SELECT id::text FROM department_catalogs"));
        Assert.Equal(
            RedesignedContentBaselineManifest.ContactCatalogId.ToString(),
            await ReadScalarStringAsync(dbContext, "SELECT id::text FROM contact_catalogs"));
    }

    [Fact]
    public async Task Human_publication_event_succeeds_and_null_correlation_fails()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        await dbContext.Database.ExecuteSqlRawAsync(
            InsertEventSql(
                Guid.NewGuid(),
                RedesignedContentBaselineManifest.CompanyProfileId,
                RedesignedContentBaselineManifest.CompanyProfileRevisionId,
                "Human",
                null,
                Guid.NewGuid(),
                Guid.NewGuid()));
        await AssertSqlStateAsync(
            dbContext,
            """
            INSERT INTO company_profile_publication_events (
              id, company_profile_id, company_profile_revision_id, actor_kind, entra_tenant_id, actor_object_id,
              system_actor_code, baseline_id, baseline_payload_sha256, correlation_id, published_at)
            VALUES (
              '55555555-5555-5555-5555-555555550099',
              '22222222-2222-2222-2222-222222222201',
              '55555555-5555-5555-5555-555555550001',
              'Human',
              'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa1',
              'bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbb1',
              NULL, NULL, NULL, NULL, TIMESTAMPTZ '2026-01-01 00:00:00+00')
            """,
            "23502");
    }

    [Fact]
    public async Task Duplicate_system_baseline_event_fails()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        await AssertCheckFailsAsync(
            dbContext,
            InsertEventSql(
                Guid.NewGuid(),
                RedesignedContentBaselineManifest.CompanyProfileId,
                RedesignedContentBaselineManifest.CompanyProfileRevisionId,
                "SystemBaseline",
                RedesignedContentBaselineManifest.ComputeContentChecksumHex(),
                null,
                null));
    }

    [Fact]
    public void Migration_B_finalizes_constraints_before_marker_insertion()
    {
        var migrationPath = Path.Combine(
            FindBackendDirectory(),
            "src",
            "A.Square.PublicApi.Persistence",
            "Migrations",
            MigrationB + ".cs");
        var migration = File.ReadAllText(migrationPath);
        var baselineBodyIndex = migration.IndexOf("BuildBaselineBody()", StringComparison.Ordinal);
        var markerIndex = migration.IndexOf("BuildMarkerInsert()", StringComparison.Ordinal);
        var firstAlterColumnIndex = migration.IndexOf("AlterColumn<string>(", StringComparison.Ordinal);
        Assert.True(baselineBodyIndex >= 0);
        Assert.True(markerIndex > baselineBodyIndex);
        Assert.True(firstAlterColumnIndex > baselineBodyIndex);
        Assert.True(markerIndex > firstAlterColumnIndex);
        Assert.Contains("AppendPreMarkerConstraintGuard", File.ReadAllText(Path.Combine(
            FindBackendDirectory(),
            "src",
            "A.Square.PublicApi.Persistence",
            "ContentBaseline",
            "ApplyRedesignedContentBaselineSql.cs")), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Marker_insertion_requires_finalized_transitional_constraints()
    {
        await using var factory = new PostgresWebApplicationFactory(_fixture.ConnectionString);
        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        await ResetSchemaAsync(dbContext);
        await dbContext.Database.GetService<IMigrator>().MigrateAsync(MigrationA);
        await dbContext.Database.OpenConnectionAsync();
        await using (var command = dbContext.Database.GetDbConnection().CreateCommand())
        {
            command.CommandText = ApplyRedesignedContentBaselineSql.BuildBaselineBody();
            await command.ExecuteNonQueryAsync();
        }

        var exception = await Assert.ThrowsAnyAsync<Exception>(async () =>
        {
            await dbContext.Database.OpenConnectionAsync();
            await using var command = dbContext.Database.GetDbConnection().CreateCommand();
            command.CommandText = ApplyRedesignedContentBaselineSql.BuildMarkerInsert();
            await command.ExecuteNonQueryAsync();
        });
        Assert.Equal("ASQ72", RequirePostgres(exception).SqlState);
        Assert.Equal(0, await CountAsync(dbContext, "SELECT COUNT(*) FROM content_baseline_applications"));
    }

    [Fact]
    public async Task Matching_marker_with_applied_state_is_a_no_op()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        await dbContext.Database.OpenConnectionAsync();
        await using (var command = dbContext.Database.GetDbConnection().CreateCommand())
        {
            command.CommandText = ApplyRedesignedContentBaselineSql.Build();
            await command.ExecuteNonQueryAsync();
        }

        Assert.Equal(1, await CountAsync(dbContext, "SELECT COUNT(*) FROM content_baseline_applications"));
        Assert.Equal(7, await CountNewRootsAsync(dbContext));
    }

    [Fact]
    public async Task Marker_with_wrong_checksum_fails()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        await dbContext.Database.ExecuteSqlRawAsync(
            """
            UPDATE content_baseline_applications
            SET content_checksum = '0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef'
            """);

        var exception = await Assert.ThrowsAnyAsync<Exception>(async () =>
        {
            await dbContext.Database.OpenConnectionAsync();
            await using var command = dbContext.Database.GetDbConnection().CreateCommand();
            command.CommandText = ApplyRedesignedContentBaselineSql.BuildBaselineBody();
            await command.ExecuteNonQueryAsync();
        });
        Assert.Equal("ASQ70", RequirePostgres(exception).SqlState);
    }

    [Fact]
    public async Task Marker_with_incomplete_baseline_state_fails()
    {
        await using var factory = new PostgresWebApplicationFactory(_fixture.ConnectionString);
        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        await ResetSchemaAsync(dbContext);
        await dbContext.Database.GetService<IMigrator>().MigrateAsync(MigrationA);
        var checksum = RedesignedContentBaselineManifest.ComputeContentChecksumHex();
        await dbContext.Database.OpenConnectionAsync();
        await using (var command = dbContext.Database.GetDbConnection().CreateCommand())
        {
            command.CommandText =
                "INSERT INTO content_baseline_applications (id, baseline_id, content_checksum, applied_at, system_actor_code, migration_correlation_id) VALUES ('66666666-6666-6666-6666-666666666699', 'wp14-approved-v1', '"
                + checksum
                + "', TIMESTAMPTZ '2026-01-01 00:00:00+00', 'wp14-baseline-migration', '66666666-6666-6666-6666-666666666601')";
            await command.ExecuteNonQueryAsync();
        }

        var exception = await Assert.ThrowsAnyAsync<Exception>(async () =>
        {
            await dbContext.Database.OpenConnectionAsync();
            await using var command = dbContext.Database.GetDbConnection().CreateCommand();
            command.CommandText = ApplyRedesignedContentBaselineSql.BuildBaselineBody();
            await command.ExecuteNonQueryAsync();
        });
        Assert.Equal("ASQ71", RequirePostgres(exception).SqlState);
    }

    [Fact]
    public async Task Typed_event_with_wrong_root_revision_pair_fails()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        await AssertCheckFailsAsync(
            dbContext,
            $"""
            INSERT INTO department_publication_events (
              id, department_id, department_revision_id, actor_kind, entra_tenant_id, actor_object_id,
              system_actor_code, baseline_id, baseline_payload_sha256, correlation_id, published_at)
            VALUES (
              '55555555-5555-5555-5555-555555550099',
              '{RedesignedContentBaselineManifest.ItDepartmentId}',
              '{RedesignedContentBaselineManifest.MarketingDepartmentRevisionId}',
              'Human',
              'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa1',
              'bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbb1',
              NULL, NULL, NULL, '{Guid.NewGuid()}', TIMESTAMPTZ '2026-01-01 00:00:00+00')
            """);
    }

    [Fact]
    public async Task Duplicate_service_catalog_membership_and_display_order_fail()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        var existing = RedesignedContentBaselineManifest.ServiceCatalogEntries.First(
            entry => entry.RevisionId == RedesignedContentBaselineManifest.ItServiceCatalogRevisionId);
        await AssertCheckFailsAsync(
            dbContext,
            $"""
            INSERT INTO service_catalog_entries (id, service_catalog_revision_id, department_id, service_id, display_order)
            VALUES (
              '55555555-5555-5555-5555-555555557099',
              '{existing.RevisionId}',
              '{existing.DepartmentId}',
              '{existing.ServiceId}',
              99)
            """);
        await AssertCheckFailsAsync(
            dbContext,
            $"""
            INSERT INTO service_catalog_entries (id, service_catalog_revision_id, department_id, service_id, display_order)
            VALUES (
              '55555555-5555-5555-5555-555555557098',
              '{existing.RevisionId}',
              '{existing.DepartmentId}',
              '{RedesignedContentBaselineManifest.Services.First(service => service.DepartmentId == existing.DepartmentId && service.Id != existing.ServiceId).Id}',
              {existing.DisplayOrder})
            """);
    }

    [Fact]
    public async Task Duplicate_contact_catalog_membership_and_display_order_fail()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        var existingOrder = await ReadScalarStringAsync(
            dbContext,
            """
            SELECT display_order::text
            FROM contact_catalog_entries
            ORDER BY display_order
            LIMIT 1
            """);
        await AssertCheckFailsAsync(
            dbContext,
            $"""
            INSERT INTO contact_catalog_entries (id, contact_catalog_revision_id, contact_channel_id, display_order)
            VALUES (
              '55555555-5555-5555-5555-555555558099',
              '{RedesignedContentBaselineManifest.ContactCatalogRevisionId}',
              '{RedesignedContentBaselineManifest.EmailContactChannelId}',
              99)
            """);
        await AssertCheckFailsAsync(
            dbContext,
            $"""
            INSERT INTO contact_catalog_entries (id, contact_catalog_revision_id, contact_channel_id, display_order)
            VALUES (
              '55555555-5555-5555-5555-555555558098',
              '{RedesignedContentBaselineManifest.ContactCatalogRevisionId}',
              '{RedesignedContentBaselineManifest.InstagramContactChannelId}',
              {existingOrder})
            """);
    }

    [Fact]
    public async Task Published_root_history_cannot_be_orphaned()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        await AssertSqlStateAsync(
            dbContext,
            $"""
            DELETE FROM department_revisions
            WHERE id = '{RedesignedContentBaselineManifest.ItDepartmentRevisionId}'
            """,
            "ASQ01");
        await AssertCheckFailsAsync(
            dbContext,
            $"""
            UPDATE departments
            SET published_revision_id = '{RedesignedContentBaselineManifest.MarketingDepartmentRevisionId}'
            WHERE id = '{RedesignedContentBaselineManifest.ItDepartmentId}'
            """);
        await AssertCheckFailsAsync(
            dbContext,
            """
            UPDATE departments
            SET published_revision_id = NULL, published_event_id = '55555555-5555-5555-5555-555555550091'
            WHERE slug = 'it-solutions'
            """);
    }

    [Fact]
    public async Task Unsupported_home_block_kind_and_channel_types_fail()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        await AssertCheckFailsAsync(
            dbContext,
            $"""
            INSERT INTO home_content_block_revisions (id, company_profile_revision_id, block_kind, title, description, display_order)
            VALUES (
              '55555555-5555-5555-5555-555555559099',
              '{RedesignedContentBaselineManifest.CompanyProfileRevisionId}',
              'Unsupported',
              'X',
              'Y',
              99)
            """);
        await AssertCheckFailsAsync(
            dbContext,
            """
            INSERT INTO contact_channels (
              id, company_profile_id, canonical_channel_key, channel_type, label, value, is_published, display_order, created_at, updated_at)
            VALUES (
              '33333333-3333-3333-3333-333333333399',
              '22222222-2222-2222-2222-222222222201',
              'extra-channel',
              'unsupported',
              'Extra',
              'extra',
              FALSE,
              9,
              TIMESTAMPTZ '2026-01-01 00:00:00+00',
              TIMESTAMPTZ '2026-01-01 00:00:00+00')
            """);
        await AssertCheckFailsAsync(
            dbContext,
            $"""
            INSERT INTO contact_channel_revisions (
              id, contact_channel_id, schema_version, content_checksum, channel_type, label, value, url, created_at, created_by_tenant_id, created_by_object_id)
            VALUES (
              '55555555-5555-5555-5555-555555559098',
              '{RedesignedContentBaselineManifest.EmailContactChannelId}',
              1,
              '{new string('a', 64)}',
              'unsupported',
              'X',
              'x@y.z',
              NULL,
              TIMESTAMPTZ '2026-01-01 00:00:00+00',
              NULL,
              NULL)
            """);
    }

    [Fact]
    public async Task Immutable_history_tables_reject_update_and_delete_with_ASQ01()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        string[] tables =
        [
            "company_profile_revisions",
            "home_content_block_revisions",
            "company_value_revisions",
            "department_revisions",
            "department_feature_revisions",
            "service_revisions",
            "contact_channel_revisions",
            "department_catalog_revisions",
            "department_catalog_entries",
            "service_catalog_revisions",
            "service_catalog_entries",
            "contact_catalog_revisions",
            "contact_catalog_entries",
            "company_profile_publication_events",
            "department_publication_events",
            "service_publication_events",
            "contact_channel_publication_events",
            "department_catalog_publication_events",
            "service_catalog_publication_events",
            "contact_catalog_publication_events",
        ];

        foreach (var table in tables)
        {
            await AssertSqlStateAsync(dbContext, $"UPDATE {table} SET id = id", "ASQ01");
            await AssertSqlStateAsync(dbContext, $"DELETE FROM {table}", "ASQ01");
        }
    }

    private static string InsertEventSql(
        Guid id,
        Guid rootId,
        Guid revisionId,
        string actorKind,
        string? sha,
        Guid? tenant,
        Guid? actor)
    {
        var shaSql = sha is null ? "NULL" : $"'{sha}'";
        var tenantSql = tenant is null ? "NULL" : $"'{tenant.Value}'";
        var actorSql = actor is null ? "NULL" : $"'{actor.Value}'";
        var systemCode = actorKind == "SystemBaseline" ? "'wp14-baseline-migration'" : "NULL";
        var baselineId = actorKind == "SystemBaseline" ? "'wp14-approved-v1'" : "NULL";
        return $"""
            INSERT INTO company_profile_publication_events (
              id, company_profile_id, company_profile_revision_id, actor_kind, entra_tenant_id, actor_object_id,
              system_actor_code, baseline_id, baseline_payload_sha256, correlation_id, published_at)
            VALUES (
              '{id}', '{rootId}', '{revisionId}', '{actorKind}', {tenantSql}, {actorSql},
              {systemCode}, {baselineId}, {shaSql}, '{Guid.NewGuid()}', TIMESTAMPTZ '2026-01-01 00:00:00+00')
            """;
    }

    private static async Task AssertBaselineAbsentAsync(PublicWebsiteDbContext dbContext)
    {
        Assert.Equal(0, await CountAsync(dbContext, "SELECT COUNT(*) FROM company_profile_revisions"));
        Assert.Equal(0, await CountAsync(dbContext, "SELECT COUNT(*) FROM department_revisions"));
        Assert.Equal(0, await CountAsync(dbContext, "SELECT COUNT(*) FROM service_revisions"));
        Assert.Equal(0, await CountAsync(dbContext, "SELECT COUNT(*) FROM department_catalog_entries"));
        Assert.Equal(0, await CountAsync(dbContext, "SELECT COUNT(*) FROM company_profile_publication_events"));
        Assert.Equal(0, await CountAsync(dbContext, "SELECT COUNT(*) FROM content_baseline_applications"));
        Assert.Equal(0, await CountAsync(dbContext, "SELECT COUNT(*) FROM department_catalogs"));
        Assert.Equal(0, await CountAsync(dbContext, "SELECT COUNT(*) FROM service_catalogs"));
        Assert.Equal(0, await CountAsync(dbContext, "SELECT COUNT(*) FROM contact_catalogs"));
        Assert.Equal(0, await CountAsync(dbContext, "SELECT COUNT(*) FROM company_profile WHERE published_revision_id IS NOT NULL"));
    }

    private static async Task<int> CountNewRootsAsync(PublicWebsiteDbContext dbContext) =>
        await CountAsync(
            dbContext,
            """
            SELECT
              (SELECT COUNT(*) FROM contact_channels) +
              (SELECT COUNT(*) FROM department_catalogs) +
              (SELECT COUNT(*) FROM service_catalogs) +
              (SELECT COUNT(*) FROM contact_catalogs)
            """);

    private static async Task AssertSqlStateAsync(PublicWebsiteDbContext dbContext, string sql, string sqlState)
    {
        var exception = await Assert.ThrowsAnyAsync<Exception>(() => dbContext.Database.ExecuteSqlRawAsync(sql));
        Assert.Equal(sqlState, RequirePostgres(exception).SqlState);
    }

    private static async Task AssertCheckFailsAsync(PublicWebsiteDbContext dbContext, string sql)
    {
        await Assert.ThrowsAnyAsync<Exception>(() => dbContext.Database.ExecuteSqlRawAsync(sql));
    }

    private static PostgresException RequirePostgres(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is PostgresException postgres)
            {
                return postgres;
            }
        }

        throw new InvalidOperationException($"Expected PostgresException, received {exception}");
    }

    private static async Task ResetSchemaAsync(PublicWebsiteDbContext dbContext) =>
        await dbContext.Database.ExecuteSqlRawAsync(
            """
            DROP SCHEMA IF EXISTS public CASCADE;
            CREATE SCHEMA public;
            """);

    private static async Task<List<string>> ReadHistoryAsync(PublicWebsiteDbContext dbContext)
    {
        await dbContext.Database.OpenConnectionAsync();
        await using var command = dbContext.Database.GetDbConnection().CreateCommand();
        command.CommandText = """SELECT "MigrationId" FROM "__EFMigrationsHistory" ORDER BY "MigrationId";""";
        var values = new List<string>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            values.Add(reader.GetString(0));
        }

        return values;
    }

    private static async Task<int> CountAsync(PublicWebsiteDbContext dbContext, string sql)
    {
        await dbContext.Database.OpenConnectionAsync();
        await using var command = dbContext.Database.GetDbConnection().CreateCommand();
        command.CommandText = sql;
        return Convert.ToInt32(await command.ExecuteScalarAsync());
    }

    private static async Task<string> ReadScalarStringAsync(PublicWebsiteDbContext dbContext, string sql)
    {
        await dbContext.Database.OpenConnectionAsync();
        await using var command = dbContext.Database.GetDbConnection().CreateCommand();
        command.CommandText = sql;
        return (string)(await command.ExecuteScalarAsync())!;
    }

    private static async Task<List<string>> ReadStringListAsync(PublicWebsiteDbContext dbContext, string sql)
    {
        await dbContext.Database.OpenConnectionAsync();
        await using var command = dbContext.Database.GetDbConnection().CreateCommand();
        command.CommandText = sql;
        var values = new List<string>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            values.Add(reader.GetString(0));
        }

        return values;
    }

    private static async Task<bool> TableExistsAsync(PublicWebsiteDbContext dbContext, string table)
    {
        await dbContext.Database.OpenConnectionAsync();
        await using var command = dbContext.Database.GetDbConnection().CreateCommand();
        command.CommandText =
            """
            SELECT EXISTS (
              SELECT 1 FROM information_schema.tables
              WHERE table_schema = 'public' AND table_name = @table);
            """;
        var parameter = command.CreateParameter();
        parameter.ParameterName = "table";
        parameter.Value = table;
        command.Parameters.Add(parameter);
        return (bool)(await command.ExecuteScalarAsync())!;
    }

    private static async Task<int> RunGitAsync(params string[] arguments)
    {
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = "git",
                WorkingDirectory = FindRepoRoot(),
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            },
        };
        foreach (var argument in arguments)
        {
            process.StartInfo.ArgumentList.Add(argument);
        }

        process.Start();
        await process.WaitForExitAsync();
        return process.ExitCode;
    }

    private static string FindBackendDirectory() => Path.Combine(FindRepoRoot(), "backend");

    private static string FindRepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "AGENTS.md"))
                && Directory.Exists(Path.Combine(directory.FullName, "backend")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Repository root was not found.");
    }
}
