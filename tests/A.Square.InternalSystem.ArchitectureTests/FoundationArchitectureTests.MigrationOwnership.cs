using System.Reflection;
using System.Text.RegularExpressions;
using A.Square.InternalSystem.Persistence;
using A.Square.InternalSystem.Persistence.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace A.Square.InternalSystem.ArchitectureTests;

/// <summary>
/// Enforces D-007 migration ownership: one <see cref="InternalSystemDbContext"/>, one migrations assembly
/// (central Persistence), one snapshot and one serialized history. Modules own table mappings through
/// contributor projects only; they never own a context, migration, snapshot or provider configuration.
/// </summary>
public sealed partial class FoundationArchitectureTests
{
    private const string CentralPersistenceAssembly = "A.Square.InternalSystem.Persistence";

    /// <summary>Published migration history. Never rewrite, rename or reorder; append only via an approved change.</summary>
    private static readonly string[] PublishedMigrationIds =
    [
        "20260903050237_InitialInternalFoundation",
        "20260908212048_AddSharedAuditFoundation",
        "20260908212823_AddEmployeeProfiles",
        "20260909180000_AddIdentityModule",
        "20260909190000_AddIdentityWorkers",
        "20260909194410_AddCalendarEntries",
        "20260910165614_AddMeetingDetails",
        "20260911180000_AddMfaEnrollmentTokens",
        "20260911200000_AddWorkerSecretRotation",
        "20260913123411_AddMachineClientScopes",
        "20260916104546_AddWebsiteSourceOfTruth",
        "20260916132411_AddCanonicalDepartmentOwnership",
        "20260917155434_AddHomeContactPublicationEvents",
        "20260917173745_AddMeetingBookingStatusHistory",
        "20260918111649_AddMeetingTypesAndServiceRequestLink",
        "20260918202831_AddVendorDirectory",
        "20260919103856_AddChatAndFileStorageFoundation",
        "20260919114927_AddChatAttachmentConcurrencyToken",
        "20260919115130_AddChatEventReplayPosition",
        "20260919120000_ExpandNotificationOutboxAggregateTypes",
        "20260920005925_AddTaskManagement",
        "20260920131432_AddChatMemberArchive",
        "20260920134945_AddChatAttachmentStorageRemoved",
        "20260920151313_AddFilesRepository",
        "20260921153136_ExpandEmploymentPortalOperations",
        "20260924000000_DropEntraRoleAssignmentAuditEvents",
        "20260924125214_AddNotificationOutboxClaimedAt",
    ];

    // Known-gap pins. B-02 / O-07 (the phantom StoredFileObjectEntity mapping) is fixed, so both lists are empty;
    // any new unregistered contributor or non-snake_case table now fails the tests below.
    private static readonly string[] KnownUnregisteredContributors = [];

    private static readonly string[] KnownNonSnakeCaseTables = [];

    [Fact]
    public void Migrations_and_snapshot_are_owned_only_by_the_central_persistence_assembly()
    {
        var assemblies = LoadProductionAssemblies(LoadProductionGraph());

        var migrationTypes = FindConcreteDerivedTypes(assemblies, typeof(Migration));
        var snapshotTypes = FindConcreteDerivedTypes(assemblies, typeof(ModelSnapshot));

        Assert.All(
            migrationTypes.Concat(snapshotTypes),
            type => Assert.Equal(CentralPersistenceAssembly, type.Assembly.GetName().Name));

        Assert.All(
            migrationTypes,
            type =>
            {
                var context = type.GetCustomAttribute<DbContextAttribute>();
                Assert.NotNull(context);
                Assert.Equal(typeof(InternalSystemDbContext), context.ContextType);
            });
        Assert.Equal(
            typeof(InternalSystemDbContext),
            Assert.Single(snapshotTypes).GetCustomAttribute<DbContextAttribute>()!.ContextType);

        var migrationIds = migrationTypes
            .Select(type => type.GetCustomAttribute<MigrationAttribute>()!.Id)
            .Order(StringComparer.Ordinal)
            .ToArray();
        Assert.Equal(migrationIds.Length, migrationIds.Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(PublishedMigrationIds, migrationIds.Take(PublishedMigrationIds.Length).ToArray());
    }

    [Fact]
    public void Only_central_persistence_configures_provider_migrations_or_declares_ef_artifacts()
    {
        var root = FindRepositoryRoot();
        var centralDirectory = Path.Combine(root, "src", "Infrastructure", CentralPersistenceAssembly)
            + Path.DirectorySeparatorChar;
        var providerConfiguration = new Regex(
            @"\b(MigrationsAssembly|MigrationsHistoryTable|UseNpgsql|UseSqlServer|UseSqlite)\s*\(",
            RegexOptions.CultureInvariant);
        var efArtifactDeclaration = new Regex(
            @"(class\s+\w+[^{;]*:\s*[^{;]*\b(DbContext|Migration|ModelSnapshot)\b|\[\s*DbContext\s*\(|\[\s*Migration\s*\()",
            RegexOptions.CultureInvariant);

        var outsideCentral = ProductionSources()
            .Where(source => !source.Key.StartsWith(centralDirectory, StringComparison.OrdinalIgnoreCase))
            .ToDictionary(source => source.Key, source => source.Value, StringComparer.OrdinalIgnoreCase);

        Assert.Empty(FindTypeDeclarations(outsideCentral, providerConfiguration)
            .Select(path => Path.GetRelativePath(root, path)));
        Assert.Empty(FindTypeDeclarations(outsideCentral, efArtifactDeclaration)
            .Select(path => Path.GetRelativePath(root, path)));

        var centralOutsideMigrations = ProductionSources()
            .Where(source => source.Key.StartsWith(centralDirectory, StringComparison.OrdinalIgnoreCase))
            .Where(source => !source.Key.Contains(
                $"{Path.DirectorySeparatorChar}Migrations{Path.DirectorySeparatorChar}",
                StringComparison.OrdinalIgnoreCase))
            .ToDictionary(source => source.Key, source => source.Value, StringComparer.OrdinalIgnoreCase);
        Assert.Equal(
            ["InternalSystemDbContext.cs"],
            FindTypeDeclarations(centralOutsideMigrations, efArtifactDeclaration)
                .Select(Path.GetFileName)
                .Order(StringComparer.Ordinal)
                .ToArray());
    }

    [Fact]
    public void Contributor_assemblies_are_module_persistence_projects_and_never_reference_the_central_project()
    {
        var graph = LoadProductionGraph();
        var central = graph.Values.Single(project => project.Name == CentralPersistenceAssembly).Path;

        var contributorAssemblies = InternalModelConfigurationCatalog.CreateApprovedContributors()
            .Select(contributor => contributor.GetType().Assembly.GetName().Name!)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToArray();
        Assert.NotEmpty(contributorAssemblies);

        // Layout B: every table-owning module keeps its mapping in a dedicated, mapping-only *.Persistence project.
        Assert.All(
            contributorAssemblies,
            name => Assert.EndsWith(".Persistence", name, StringComparison.Ordinal));

        foreach (var assemblyName in contributorAssemblies)
        {
            var project = graph.Values.Single(candidate => candidate.Name == assemblyName);
            Assert.DoesNotContain(
                project.References,
                reference => ProjectPathComparer.Equals(reference, central));
        }
    }

    [Fact]
    public void Every_production_contributor_is_registered_in_the_catalog_except_known_gaps()
    {
        var assemblies = LoadProductionAssemblies(LoadProductionGraph());
        var registered = InternalModelConfigurationCatalog.CreateApprovedContributors()
            .Select(contributor => contributor.GetType())
            .ToHashSet();

        var unregistered = FindConcreteDerivedTypes(assemblies, typeof(IInternalModelConfigurationContributor))
            .Where(type => !registered.Contains(type))
            .Select(type => type.FullName!)
            .Order(StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(KnownUnregisteredContributors, unregistered);
    }

    [Fact]
    public void Production_model_maps_every_table_once_with_snake_case_names_except_known_gaps()
    {
        var model = new ModelBuilder();
        InternalModelConfigurationCatalog.Apply(model, InternalModelConfigurationCatalog.CreateApprovedContributors());

        var tables = model.Model.GetEntityTypes()
            .Select(entityType => (Schema: entityType.GetSchema(), Name: entityType.GetTableName()))
            .Where(table => table.Name is not null)
            .ToArray();

        Assert.Equal(
            [],
            tables.GroupBy(table => (table.Schema, table.Name))
                .Where(group => group.Count() > 1)
                .Select(group => group.Key.Name)
                .Order(StringComparer.Ordinal)
                .ToArray());

        var nonSnakeCase = new Regex("^[a-z][a-z0-9_]*$", RegexOptions.CultureInvariant);
        Assert.Equal(
            KnownNonSnakeCaseTables,
            tables.Select(table => table.Name!)
                .Where(name => !nonSnakeCase.IsMatch(name))
                .Order(StringComparer.Ordinal)
                .ToArray());
    }
}
