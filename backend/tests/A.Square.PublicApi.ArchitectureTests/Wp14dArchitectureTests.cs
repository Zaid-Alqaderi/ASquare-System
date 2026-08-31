using A.Square.PublicApi.Persistence;
using A.Square.PublicApi.Persistence.ContentBaseline;
using System.Text.RegularExpressions;

namespace A.Square.PublicApi.ArchitectureTests;

public sealed class Wp14dArchitectureTests
{
    [Fact]
    public void Typed_publication_events_exist_and_polymorphic_tables_do_not()
    {
        var snapshot = ReadPersistenceFile("Migrations", "PublicWebsiteDbContextModelSnapshot.cs");
        string[] typed =
        [
            "company_profile_publication_events",
            "department_publication_events",
            "service_publication_events",
            "contact_channel_publication_events",
            "department_catalog_publication_events",
            "service_catalog_publication_events",
            "contact_catalog_publication_events",
        ];
        foreach (var table in typed)
        {
            Assert.Contains($"ToTable(\"{table}\"", snapshot, StringComparison.Ordinal);
        }

        Assert.DoesNotContain("content_publication_events", snapshot, StringComparison.Ordinal);
        Assert.DoesNotContain("ToTable(\"publication_events\"", snapshot, StringComparison.Ordinal);
        Assert.DoesNotContain("content_entries", snapshot, StringComparison.Ordinal);
        Assert.DoesNotContain("jsonb_content", snapshot, StringComparison.Ordinal);
        Assert.DoesNotContain("generic_content", snapshot, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Initial_wp14_does_not_add_career_cms_roots()
    {
        var snapshot = ReadPersistenceFile("Migrations", "PublicWebsiteDbContextModelSnapshot.cs");
        Assert.DoesNotContain("career_opportunity_revisions", snapshot, StringComparison.Ordinal);
        Assert.DoesNotContain("career_opportunity_publication_events", snapshot, StringComparison.Ordinal);
        Assert.DoesNotContain("CareerOpportunityRevision", snapshot, StringComparison.Ordinal);
    }

    [Fact]
    public void Historical_migrations_remain_eight_and_migration_a_has_no_delete_data()
    {
        var directory = Path.Combine(FindBackendDirectory(), "src", "A.Square.PublicApi.Persistence", "Migrations");
        string[] historical =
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
        foreach (var id in historical)
        {
            Assert.True(File.Exists(Path.Combine(directory, id + ".cs")));
            Assert.True(File.Exists(Path.Combine(directory, id + ".Designer.cs")));
        }

        var migrationFiles = Directory.GetFiles(directory, "*_*.cs")
            .Select(Path.GetFileName)
            .Where(name => name is not null && !name.EndsWith(".Designer.cs", StringComparison.Ordinal))
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();
        Assert.Equal(
            historical.Concat(
                [
                    "20260826194735_AddContentSourceOfTruthFoundation",
                    "20260826200109_ApplyRedesignedContentBaseline",
                    "20260831024024_AddCareerOpportunityAudit",
                ])
                .Select(id => id + ".cs")
                .ToArray(),
            migrationFiles);

        var migrationA = File.ReadAllText(Path.Combine(directory, "20260826194735_AddContentSourceOfTruthFoundation.cs"));
        Assert.DoesNotContain("DeleteData", migrationA, StringComparison.Ordinal);
        Assert.Contains("USING ERRCODE = 'ASQ01'", migrationA, StringComparison.Ordinal);
        Assert.DoesNotContain("asq01", migrationA, StringComparison.Ordinal);
        Assert.DoesNotContain("suppressTransaction", migrationA, StringComparison.Ordinal);
        Assert.DoesNotContain("char(64)", migrationA, StringComparison.Ordinal);

        var migrationB = File.ReadAllText(Path.Combine(directory, "20260826200109_ApplyRedesignedContentBaseline.cs"));
        Assert.DoesNotContain("suppressTransaction", migrationB, StringComparison.Ordinal);
        Assert.DoesNotContain("DeleteData", migrationB, StringComparison.Ordinal);
        var baselineBodyIndex = migrationB.IndexOf("BuildBaselineBody()", StringComparison.Ordinal);
        var markerIndex = migrationB.IndexOf("BuildMarkerInsert()", StringComparison.Ordinal);
        var alterColumnIndex = migrationB.IndexOf("AlterColumn<string>(", StringComparison.Ordinal);
        Assert.True(baselineBodyIndex >= 0);
        Assert.True(markerIndex > alterColumnIndex);
        Assert.True(alterColumnIndex > baselineBodyIndex);
    }

    [Fact]
    public void Seven_root_manifest_and_four_root_tables_are_locked()
    {
        Assert.Equal("33333333-3333-3333-3333-333333333301", RedesignedContentBaselineManifest.EmailContactChannelId.ToString());
        Assert.Equal("33333333-3333-3333-3333-333333333302", RedesignedContentBaselineManifest.InstagramContactChannelId.ToString());
        Assert.Equal("44444444-4444-4444-4444-444444444401", RedesignedContentBaselineManifest.DepartmentCatalogId.ToString());
        Assert.Equal("44444444-4444-4444-4444-444444444411", RedesignedContentBaselineManifest.ItServiceCatalogId.ToString());
        Assert.Equal("44444444-4444-4444-4444-444444444412", RedesignedContentBaselineManifest.EventsServiceCatalogId.ToString());
        Assert.Equal("44444444-4444-4444-4444-444444444413", RedesignedContentBaselineManifest.MarketingServiceCatalogId.ToString());
        Assert.Equal("44444444-4444-4444-4444-444444444421", RedesignedContentBaselineManifest.ContactCatalogId.ToString());
        Assert.Equal("wp14-approved-v1", RedesignedContentBaselineManifest.BaselineId);
        Assert.Equal("wp14-baseline-migration", RedesignedContentBaselineManifest.SystemActorCode);
        Assert.Equal("ASQ01", ContentSchemaConstraints.ImmutableHistorySqlState);
        Assert.Matches("^[0-9a-f]{64}$", RedesignedContentBaselineManifest.ComputeContentChecksumHex());

        var snapshot = ReadPersistenceFile("Migrations", "PublicWebsiteDbContextModelSnapshot.cs");
        Assert.Contains("ToTable(\"contact_channels\"", snapshot, StringComparison.Ordinal);
        Assert.Contains("ToTable(\"department_catalogs\"", snapshot, StringComparison.Ordinal);
        Assert.Contains("ToTable(\"service_catalogs\"", snapshot, StringComparison.Ordinal);
        Assert.Contains("ToTable(\"contact_catalogs\"", snapshot, StringComparison.Ordinal);
        Assert.Contains("ux_department_catalogs_singleton_key", snapshot, StringComparison.Ordinal);
    }

    [Fact]
    public void Service_slug_remains_varchar_100_in_model_snapshot()
    {
        var snapshot = ReadPersistenceFile("Migrations", "PublicWebsiteDbContextModelSnapshot.cs");
        var serviceBlock = Regex.Match(
            snapshot,
            @"modelBuilder\.Entity\(""A\.Square\.PublicApi\.Modules\.Departments\.Domain\.Service""[\s\S]+?b\.ToTable\(""services""",
            RegexOptions.Multiline);
        Assert.True(serviceBlock.Success);
        Assert.Contains(".HasMaxLength(100)", serviceBlock.Value, StringComparison.Ordinal);
        Assert.DoesNotContain(".HasMaxLength(200)", serviceBlock.Value, StringComparison.Ordinal);
    }

    [Fact]
    public void D20_status_records_wp14d_implementation_without_rewriting_d01_d19()
    {
        var rules = File.ReadAllText(Path.Combine(FindRepoRoot(), "docs", "RULES.md"));
        var systemDesign = File.ReadAllText(Path.Combine(FindRepoRoot(), "docs", "architecture", "SYSTEM_DESIGN.md"));
        Assert.Contains("implemented in WP14D", rules, StringComparison.Ordinal);
        Assert.Contains("implemented in WP14D", systemDesign, StringComparison.Ordinal);
        Assert.DoesNotContain("WP14C documentation; implementation deferred", rules, StringComparison.Ordinal);
        Assert.DoesNotContain("WP14C documentation; implementation deferred", systemDesign, StringComparison.Ordinal);
        Assert.Contains("| D-18   | Launch internal roles, transition matrix, inbox/audit; assignment/reopen/correction/portal deletion deferred                                                              | Locked architecture — implementation not started                                                                                                                      |", systemDesign, StringComparison.Ordinal);
        Assert.Contains("| D-19   | WP13 PDF intake boundary: minimal bounded envelope only; custom structural parser removed; Clean requires Defender plus isolated post-upload structural/policy validation | Locked architecture — additive WP13 correction; intake implemented; isolated validator not implemented                                                                |", systemDesign, StringComparison.Ordinal);
    }

    [Fact]
    public void Content_commands_and_controllers_are_isolated_to_internal_projects()
    {
        var backendSrc = Path.Combine(FindBackendDirectory(), "src");
        var commandFiles = Directory.GetFiles(
            backendSrc,
            "ContentManagementContracts.cs",
            SearchOption.AllDirectories);
        var commandFile = Assert.Single(commandFiles);
        Assert.Contains("A.Square.InternalApi", commandFile, StringComparison.Ordinal);
        var commandContracts = File.ReadAllText(commandFile);
        Assert.Contains("record SaveSiteDraftCommand", commandContracts, StringComparison.Ordinal);
        Assert.Contains("record PublishContentCommand", commandContracts, StringComparison.Ordinal);
        var hostControllers = Directory.GetFiles(
            Path.Combine(backendSrc, "Modules"),
            "*Content*Controller*.cs",
            SearchOption.AllDirectories);
        Assert.NotEmpty(hostControllers);
        Assert.All(hostControllers, path =>
            Assert.Contains("A.Square.InternalApi", path, StringComparison.Ordinal));

        var publicHostProject = File.ReadAllText(Path.Combine(
            backendSrc,
            "A.Square.PublicApi.Host",
            "A.Square.PublicApi.Host.csproj"));
        Assert.DoesNotContain(
            "A.Square.InternalApi.Modules.ContentGovernance",
            publicHostProject,
            StringComparison.Ordinal);
    }

    [Fact]
    public void Optional_feature_description_is_recorded_in_model_and_d20_clarification()
    {
        var configuration = File.ReadAllText(Path.Combine(
            FindBackendDirectory(),
            "src",
            "Modules",
            "Departments",
            "A.Square.PublicApi.Modules.Departments.Infrastructure",
            "DepartmentFeatureRevisionConfiguration.cs"));
        Assert.Contains(".IsRequired(false)", configuration, StringComparison.Ordinal);
        Assert.Contains(
            "description IS NULL OR description ~ '[^[:space:]]'",
            configuration,
            StringComparison.Ordinal);
        Assert.DoesNotContain("length(btrim(description))", configuration, StringComparison.Ordinal);

        var snapshot = ReadPersistenceFile("Migrations", "PublicWebsiteDbContextModelSnapshot.cs");
        var featureBlock = Regex.Match(
            snapshot,
            @"modelBuilder\.Entity\(""A\.Square\.PublicApi\.Modules\.Departments\.Domain\.DepartmentFeatureRevision""[\s\S]+?b\.ToTable\(""department_feature_revisions""",
            RegexOptions.Multiline);
        Assert.True(featureBlock.Success);
        Assert.DoesNotContain(".IsRequired()", featureBlock.Value.Split("Description")[1].Split("DisplayOrder")[0], StringComparison.Ordinal);
        Assert.Contains(
            "description IS NULL OR description ~ '[^[:space:]]'",
            snapshot,
            StringComparison.Ordinal);

        var migrationA = ReadPersistenceFile("Migrations", "20260826194735_AddContentSourceOfTruthFoundation.cs");
        Assert.Contains(
            "description IS NULL OR description ~ '[^[:space:]]'",
            migrationA,
            StringComparison.Ordinal);
        Assert.DoesNotContain("length(btrim(description))", migrationA, StringComparison.Ordinal);

        var d20 = File.ReadAllText(Path.Combine(FindRepoRoot(), "docs", "architecture", "decisions", "D-20-REDESIGNED-CONTENT-SOURCE-OF-TRUTH.md"));
        Assert.Contains("Owner clarification (2026-08-28)", d20, StringComparison.Ordinal);
        Assert.Contains("description: string | null", d20, StringComparison.Ordinal);

        var baselineSql = File.ReadAllText(Path.Combine(
            FindBackendDirectory(),
            "src",
            "A.Square.PublicApi.Persistence",
            "ContentBaseline",
            "ApplyRedesignedContentBaselineSql.cs"));
        Assert.Contains("+ \"NULL, \"", baselineSql, StringComparison.Ordinal);
        Assert.Contains("Q(feature.Title)", baselineSql, StringComparison.Ordinal);
        Assert.DoesNotContain(
            "+ Q(feature.Title) + \", \"\n                + Q(feature.Title)",
            baselineSql,
            StringComparison.Ordinal);

        var manifest = File.ReadAllText(Path.Combine(
            FindBackendDirectory(),
            "src",
            "A.Square.PublicApi.Persistence",
            "ContentBaseline",
            "RedesignedContentBaselineManifest.cs"));
        Assert.Contains("Append(feature.Title).Append('|').Append(NullMarker)", manifest, StringComparison.Ordinal);
        Assert.DoesNotContain("Append(feature.Title).Append('|').Append(feature.Title)", manifest, StringComparison.Ordinal);
    }

    private static string ReadPersistenceFile(params string[] parts) =>
        File.ReadAllText(Path.Combine(new[] { FindBackendDirectory(), "src", "A.Square.PublicApi.Persistence" }.Concat(parts).ToArray()));

    private static string FindBackendDirectory() => Path.Combine(FindRepoRoot(), "backend");

    private static string FindRepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "docs", "architecture", "API_CONTRACT.md"))
                && File.Exists(Path.Combine(directory.FullName, "AGENTS.md")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Repository root was not found.");
    }
}
