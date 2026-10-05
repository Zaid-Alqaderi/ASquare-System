using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Runtime.Loader;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Calendar.Persistence;
using A.Square.InternalSystem.Careers.Persistence;
using A.Square.InternalSystem.Chat.Persistence;
using A.Square.InternalSystem.FilesRepository.Persistence;
using A.Square.InternalSystem.FileStorage.Persistence;
using A.Square.InternalSystem.Identity.Persistence;
using A.Square.InternalSystem.MeetingDetails.Persistence;
using A.Square.InternalSystem.Notes.Persistence;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Organization.Persistence;
using A.Square.InternalSystem.Persistence;
using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Profiles.Persistence;
using A.Square.InternalSystem.Projects.Persistence;
using A.Square.InternalSystem.Reports.Persistence;
using A.Square.InternalSystem.Services.Persistence;
using A.Square.InternalSystem.SharedAudit.Persistence;
using A.Square.InternalSystem.TaskManagement.Persistence;
using A.Square.InternalSystem.VendorDirectory.Persistence;
using A.Square.InternalSystem.Website.Cms.Persistence;
using A.Square.InternalSystem.Website.Content.Persistence;
using A.Square.InternalSystem.Website.Submissions.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace A.Square.InternalSystem.ArchitectureTests;

public sealed partial class FoundationArchitectureTests
{
    [Fact]
    public void Production_project_graph_has_no_cycles_and_obeys_layer_boundaries()
    {
        var graph = LoadProductionGraph();
        Assert.Empty(FindCycles(graph));

        foreach (var project in graph.Values)
        {
            var referencedNames = project.References.Select(path => graph[path].Name).ToArray();
            var frameworkDependencies = project.Packages
                .Concat(project.FrameworkReferences)
                .Concat(project.AssemblyReferences)
                .Concat(project.Sdks)
                .ToArray();
            if (project.Name.EndsWith(".Domain", StringComparison.Ordinal) ||
                project.Name.EndsWith(".Domain.Abstractions", StringComparison.Ordinal))
            {
                Assert.DoesNotContain(referencedNames, IsOuterLayer);
                Assert.DoesNotContain(frameworkDependencies, IsFrameworkDependency);
            }

            if (project.Name.EndsWith(".Application", StringComparison.Ordinal) ||
                project.Name.EndsWith(".Application.Abstractions", StringComparison.Ordinal))
            {
                Assert.DoesNotContain(referencedNames, IsOuterLayer);
                Assert.DoesNotContain(frameworkDependencies, IsFrameworkDependency);
            }

            if (project.Name.EndsWith(".Api", StringComparison.Ordinal))
            {
                var modulePrefix = project.Name[..^".Api".Length];
                Assert.DoesNotContain(referencedNames, reference =>
                    reference.EndsWith(".Infrastructure", StringComparison.Ordinal) &&
                    !reference.Equals($"{modulePrefix}.Infrastructure", StringComparison.Ordinal));
            }
        }
    }

    [Fact]
    public void Only_host_references_the_central_writable_persistence_project()
    {
        var graph = LoadProductionGraph();
        var central = graph.Values.Single(project => project.Name == "A.Square.InternalSystem.Persistence").Path;
        var consumers = graph.Values
            .Where(project => project.References.Contains(central, ProjectPathComparer))
            .Select(project => project.Name)
            .ToArray();

        Assert.Equal(
            [
                "A.Square.InternalSystem.Bootstrap.Cli",
                "A.Square.InternalSystem.Host",
            ],
            consumers.OrderBy(name => name, StringComparer.Ordinal).ToArray());
    }

    [Fact]
    public void Module_mapping_projects_use_only_persistence_abstraction_and_own_domain()
    {
        var graph = LoadProductionGraph();

        AssertModuleMappingReferences(
            graph,
            "A.Square.InternalSystem.Organization.Persistence",
            "A.Square.InternalSystem.Organization.Domain");
        AssertModuleMappingReferences(
            graph,
            "A.Square.InternalSystem.SharedAudit.Persistence",
            "A.Square.InternalSystem.SharedAudit.Domain");
        AssertModuleMappingReferences(
            graph,
            "A.Square.InternalSystem.Profiles.Persistence",
            "A.Square.InternalSystem.Profiles.Domain");
        AssertModuleMappingReferences(
            graph,
            "A.Square.InternalSystem.Calendar.Persistence",
            "A.Square.InternalSystem.Calendar.Domain");
        AssertModuleMappingReferences(
            graph,
            "A.Square.InternalSystem.MeetingDetails.Persistence",
            "A.Square.InternalSystem.MeetingDetails.Domain");
        AssertModuleMappingReferences(graph, "A.Square.InternalSystem.Reports.Persistence", "A.Square.InternalSystem.Reports.Domain");
        AssertModuleMappingReferences(graph, "A.Square.InternalSystem.Notes.Persistence", "A.Square.InternalSystem.Notes.Domain");
    }

    private static void AssertModuleMappingReferences(
        IReadOnlyDictionary<string, ProjectNode> graph,
        string projectName,
        string domainName)
    {
        var project = graph.Values.Single(item => item.Name == projectName);
        Assert.Equal(
            new[]
            {
                domainName,
                "A.Square.InternalSystem.Persistence.Abstractions",
            }.Order(StringComparer.Ordinal),
            project.References.Select(path => graph[path].Name).Order(StringComparer.Ordinal));
        Assert.DoesNotContain(project.References, reference =>
            graph[reference].Name == "A.Square.InternalSystem.Persistence");
        Assert.DoesNotContain(project.References, reference =>
            graph[reference].Name == "A.Square.InternalSystem.Organization.Domain" &&
            !domainName.Equals("A.Square.InternalSystem.Organization.Domain", StringComparison.Ordinal));
    }

    [Fact]
    public void Exactly_one_context_migration_stream_and_snapshot_exist_in_all_production_assemblies()
    {
        var graph = LoadProductionGraph();
        var assemblies = LoadProductionAssemblies(graph);
        Assert.Equal(graph.Count, assemblies.Count);

        Assert.Equal(
            typeof(InternalSystemDbContext),
            Assert.Single(FindConcreteDerivedTypes(assemblies, typeof(DbContext))));
        Assert.Equal(PublishedMigrationIds.Length, FindConcreteDerivedTypes(assemblies, typeof(Migration)).Count);
        Assert.Single(FindConcreteDerivedTypes(assemblies, typeof(ModelSnapshot)));

        var migrationsDirectory = Path.Combine(
            FindRepositoryRoot(),
            "src",
            "Infrastructure",
            "A.Square.InternalSystem.Persistence",
            "Migrations");
        Assert.Equal(PublishedMigrationIds.Length, Directory.GetFiles(migrationsDirectory, "*Designer.cs").Length);
        Assert.Single(Directory.GetFiles(migrationsDirectory, "*ModelSnapshot.cs"));
        Assert.Equal(PublishedMigrationIds.Length, Directory.GetFiles(migrationsDirectory, "*.cs")
            .Count(path =>
                !path.EndsWith("Designer.cs", StringComparison.OrdinalIgnoreCase) &&
                !path.EndsWith("ModelSnapshot.cs", StringComparison.OrdinalIgnoreCase)));
    }

    [Fact]
    public void Shared_audit_writer_consumers_and_profiles_do_not_own_shared_audit_writes()
    {
        var graph = LoadProductionGraph();
        var assemblies = LoadProductionAssemblies(graph);
        var consumers = FindAssembliesReferencingType(assemblies, typeof(ISharedAuditEventWriter))
            .Select(assembly => assembly.GetName().Name!)
            .Order(StringComparer.Ordinal)
            .ToArray();
        // Persistence hosts most modules' audit writes (D-016). Organization.Infrastructure hosts the employment
        // command service that D-034 makes Organization's, so it appends its audit events itself.
        Assert.Equal(
            ["A.Square.InternalSystem.Organization.Infrastructure", "A.Square.InternalSystem.Persistence"],
            consumers);

        var profilesSources = Directory.GetFiles(
                Path.Combine(FindRepositoryRoot(), "src", "Modules", "Profiles"),
                "*.cs",
                SearchOption.AllDirectories)
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
            .Select(File.ReadAllText)
            .ToArray();
        Assert.DoesNotContain(
            profilesSources,
            source => source.Contains("SharedAuditEvents", StringComparison.Ordinal) ||
                      source.Contains("Set<SharedAuditEvent>", StringComparison.Ordinal) ||
                      source.Contains("DbSet<SharedAuditEvent>", StringComparison.Ordinal));

        Assert.DoesNotContain(
            graph.Values.Where(project => project.Name.StartsWith("A.Square.InternalSystem.Profiles.", StringComparison.Ordinal)),
            project => project.References.Any(reference =>
                graph[reference].Name is "A.Square.InternalSystem.SharedAudit.Domain"
                    or "A.Square.InternalSystem.SharedAudit.Persistence"
                    or "A.Square.InternalSystem.Organization.Domain"));
    }

    [Fact]
    public void Approved_contributors_share_one_catalog_and_test_only_modules_compose_deterministically()
    {
        var approved = InternalModelConfigurationCatalog.CreateApprovedContributors();
        Assert.Equal(19, approved.Length);
        Assert.Collection(
            approved,
            contributor => Assert.IsType<CareersModelConfigurationContributor>(contributor),
            contributor => Assert.IsType<ChatEntityModelContributor>(contributor),
            contributor => Assert.IsType<FileStorageModelConfigurationContributor>(contributor),
            contributor => Assert.IsType<IdentityModelConfigurationContributor>(contributor),
            contributor => Assert.IsType<OrganizationModelConfigurationContributor>(contributor),
            contributor => Assert.IsType<ServicesModelConfigurationContributor>(contributor),
            contributor => Assert.IsType<WebsiteCmsModelConfigurationContributor>(contributor),
            contributor => Assert.IsType<WebsiteContentModelConfigurationContributor>(contributor),
            contributor => Assert.IsType<WebsiteSubmissionsModelConfigurationContributor>(contributor),
            contributor => Assert.IsType<SharedAuditModelConfigurationContributor>(contributor),
            contributor => Assert.IsType<ProfilesModelConfigurationContributor>(contributor),
            contributor => Assert.IsType<CalendarModelConfigurationContributor>(contributor),
            contributor => Assert.IsType<MeetingDetailsModelConfigurationContributor>(contributor),
            contributor => Assert.IsType<VendorDirectoryModelConfigurationContributor>(contributor),
            contributor => Assert.IsType<TaskManagementModelConfigurationContributor>(contributor),
            contributor => Assert.IsType<FilesRepositoryModelConfigurationContributor>(contributor),
            contributor => Assert.IsType<ProjectsModelConfigurationContributor>(contributor),
            contributor => Assert.IsType<ReportsModelConfigurationContributor>(contributor),
            contributor => Assert.IsType<NotesModelConfigurationContributor>(contributor));

        Assert.Equal(
            approved.Length,
            approved.Select(contributor => contributor.GetType().FullName).Distinct(StringComparer.Ordinal).Count());

        // Production Apply() sorts by FullName; pin that deterministic order exactly.
        Assert.Collection(
            approved.OrderBy(contributor => contributor.GetType().FullName, StringComparer.Ordinal),
            contributor => Assert.IsType<CalendarModelConfigurationContributor>(contributor),
            contributor => Assert.IsType<CareersModelConfigurationContributor>(contributor),
            contributor => Assert.IsType<ChatEntityModelContributor>(contributor),
            contributor => Assert.IsType<FileStorageModelConfigurationContributor>(contributor),
            contributor => Assert.IsType<FilesRepositoryModelConfigurationContributor>(contributor),
            contributor => Assert.IsType<IdentityModelConfigurationContributor>(contributor),
            contributor => Assert.IsType<MeetingDetailsModelConfigurationContributor>(contributor),
            contributor => Assert.IsType<NotesModelConfigurationContributor>(contributor),
            contributor => Assert.IsType<OrganizationModelConfigurationContributor>(contributor),
            contributor => Assert.IsType<ProfilesModelConfigurationContributor>(contributor),
            contributor => Assert.IsType<ProjectsModelConfigurationContributor>(contributor),
            contributor => Assert.IsType<ReportsModelConfigurationContributor>(contributor),
            contributor => Assert.IsType<ServicesModelConfigurationContributor>(contributor),
            contributor => Assert.IsType<SharedAuditModelConfigurationContributor>(contributor),
            contributor => Assert.IsType<TaskManagementModelConfigurationContributor>(contributor),
            contributor => Assert.IsType<VendorDirectoryModelConfigurationContributor>(contributor),
            contributor => Assert.IsType<WebsiteCmsModelConfigurationContributor>(contributor),
            contributor => Assert.IsType<WebsiteContentModelConfigurationContributor>(contributor),
            contributor => Assert.IsType<WebsiteSubmissionsModelConfigurationContributor>(contributor));

        var productionModel = new ModelBuilder();
        InternalModelConfigurationCatalog.Apply(productionModel, approved);
        // Previous baseline 120 tables; D-047 adds reports, report_recipients, report_attachments and personal_notes
        // (124); meeting_notes (ReworkMeetingDetailsAppendOnly) and identity_data_protection_keys (D-038) add two more.
        Assert.Equal(126, productionModel.Model.GetEntityTypes().Count());

        var extensibilityModel = new ModelBuilder();
        InternalModelConfigurationCatalog.Apply(
            extensibilityModel,
            [new ZTestModelContributor(), new ATestModelContributor()]);
        Assert.Equal("A,Z", extensibilityModel.Model.FindAnnotation(TestContributorOrderAnnotation)?.Value);
        Assert.Empty(extensibilityModel.Model.GetEntityTypes());

        using var designContext = new InternalSystemDbContextFactory().CreateDbContext([]);
        Assert.Equal(
            productionModel.Model.GetEntityTypes().Select(entity => entity.ClrType).OrderBy(type => type.FullName),
            designContext.Model.GetEntityTypes().Select(entity => entity.ClrType).OrderBy(type => type.FullName));

        var calendarIndexNames = designContext.Model.GetEntityTypes()
            .Where(entity => entity.GetTableName() is string table &&
                             table.StartsWith("calendar_", StringComparison.Ordinal))
            .SelectMany(entity => entity.GetIndexes().Select(index => index.GetDatabaseName() ?? string.Empty))
            .Concat(
                designContext.Model.GetEntityTypes()
                    .Where(entity => entity.GetTableName() is string table &&
                                     table.StartsWith("calendar_", StringComparison.Ordinal))
                    .Select(entity => entity.FindPrimaryKey()?.GetName() ?? string.Empty))
            .Where(name => name.Length > 0)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();
        Assert.Equal(
            new[]
            {
                "ix_calendar_entries_all_day_range",
                "ix_calendar_entries_creator_client",
                "ix_calendar_entries_department_all_day",
                "ix_calendar_entries_department_timed",
                "ix_calendar_entries_project_scope",
                "ix_calendar_entries_timed_range",
                "ix_calendar_entries_visibility_type_status",
                "ix_calendar_external_participants_active",
                "pk_calendar_entries",
                "pk_calendar_entry_participants",
                "pk_calendar_external_participants",
                "ux_calendar_entry_participants_active_pair",
            },
            calendarIndexNames);
        Assert.DoesNotContain("ix_calendar_entries_archived_by_employee_id", calendarIndexNames);
        Assert.DoesNotContain("ix_calendar_entries_cancelled_by_employee_id", calendarIndexNames);
        Assert.DoesNotContain("ix_calendar_entry_participants_added_by_employee_id", calendarIndexNames);
        Assert.DoesNotContain("ix_calendar_entry_participants_employee_id", calendarIndexNames);

        var meetingDetailsIndexNames = designContext.Model.GetEntityTypes()
            .Where(entity => entity.GetTableName() is string table &&
                             table is "meeting_details" or "meeting_discussion_points" or "meeting_decisions"
                                 or "meeting_action_items")
            .SelectMany(entity => entity.GetIndexes().Select(index => index.GetDatabaseName() ?? string.Empty))
            .Concat(
                designContext.Model.GetEntityTypes()
                    .Where(entity => entity.GetTableName() is string table &&
                                     table is "meeting_details" or "meeting_discussion_points" or "meeting_decisions"
                                         or "meeting_action_items")
                    .Select(entity => entity.FindPrimaryKey()?.GetName() ?? string.Empty))
            .Where(name => name.Length > 0)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();
        Assert.Equal(
            new[]
            {
                "pk_meeting_action_items",
                "pk_meeting_decisions",
                "pk_meeting_details",
                "pk_meeting_discussion_points",
                "uq_meeting_details_calendar_entry_id",
                "ux_meeting_action_items_active_order",
                "ux_meeting_decisions_active_order",
                "ux_meeting_discussion_points_active_order",
            },
            meetingDetailsIndexNames);
        Assert.DoesNotContain("ix_meeting_details_recorded_by_employee_id", meetingDetailsIndexNames);
        Assert.DoesNotContain("ix_meeting_action_items_owner_employee_id", meetingDetailsIndexNames);
    }

    [Fact]
    public void Files_repository_and_file_storage_obey_ownership_and_package_boundaries()
    {
        var graph = LoadProductionGraph();

        var filesRepoProjects = graph.Values
            .Where(project => project.Name.StartsWith("A.Square.InternalSystem.FilesRepository.", StringComparison.Ordinal))
            .ToArray();
        Assert.Equal(5, filesRepoProjects.Length);
        Assert.All(
            filesRepoProjects,
            project =>
            {
                Assert.DoesNotContain(project.Packages, package => package.StartsWith("Azure.", StringComparison.Ordinal));
                Assert.DoesNotContain(
                    project.References,
                    reference => graph[reference].Name == "A.Square.InternalSystem.Persistence");
            });

        var fileStorageProjects = graph.Values
            .Where(project => project.Name.StartsWith("A.Square.InternalSystem.FileStorage.", StringComparison.Ordinal))
            .ToArray();
        // Application, Domain, Infrastructure, Persistence (the BuildingBlocks lifecycle project was removed by D-034).
        Assert.Equal(4, fileStorageProjects.Length);
        Assert.All(
            fileStorageProjects,
            project =>
            {
                Assert.DoesNotContain(
                    project.References,
                    reference => graph[reference].Name.EndsWith(".Api", StringComparison.Ordinal));
                Assert.DoesNotContain(
                    project.References,
                    reference => graph[reference].Name == "A.Square.InternalSystem.Persistence");
            });

        var fileStorageInfrastructure = graph.Values.Single(
            project => project.Name == "A.Square.InternalSystem.FileStorage.Infrastructure");
        // D-034: one local /storage object store; Azure is removed from the whole solution.
        Assert.DoesNotContain(
            graph.Values.SelectMany(project => project.Packages),
            package => package.StartsWith("Azure.", StringComparison.Ordinal));
        Assert.DoesNotContain(fileStorageInfrastructure.Packages, package => package.StartsWith("Azure.", StringComparison.Ordinal));

        // D-034: Chat and Submissions depend on FileStorage, never the other way round.
        var chatInfrastructure = graph.Values.Single(
            project => project.Name == "A.Square.InternalSystem.Chat.Infrastructure");
        Assert.Contains(
            chatInfrastructure.References,
            reference => graph[reference].Name == "A.Square.InternalSystem.FileStorage.Application");
        Assert.DoesNotContain(
            fileStorageProjects,
            project => project.References.Any(reference =>
                graph[reference].Name.StartsWith("A.Square.InternalSystem.Chat.", StringComparison.Ordinal)
                || graph[reference].Name.StartsWith("A.Square.InternalSystem.Website.Submissions.", StringComparison.Ordinal)));

        var filesRepoApplication = graph.Values.Single(
            project => project.Name == "A.Square.InternalSystem.FilesRepository.Application");
        Assert.Contains(
            filesRepoApplication.References,
            reference => graph[reference].Name == "A.Square.InternalSystem.FileStorage.Application");
        Assert.Contains(
            filesRepoApplication.References,
            reference => graph[reference].Name == "A.Square.InternalSystem.FileStorage.Domain");
        Assert.DoesNotContain(
            filesRepoApplication.References,
            reference => graph[reference].Name == "A.Square.InternalSystem.FileStorage.Infrastructure");

        Assert.DoesNotContain(
            fileStorageProjects,
            project => project.References.Any(reference =>
                graph[reference].Name.StartsWith("A.Square.InternalSystem.FilesRepository.", StringComparison.Ordinal)));

        var central = graph.Values.Single(project => project.Name == "A.Square.InternalSystem.Persistence");
        Assert.Contains(
            central.References,
            reference => graph[reference].Name == "A.Square.InternalSystem.FilesRepository.Application");
        Assert.Contains(
            central.References,
            reference => graph[reference].Name == "A.Square.InternalSystem.FileStorage.Application");
    }

    [Fact]
    public void Employment_application_does_not_reference_central_persistence()
    {
        var graph = LoadProductionGraph();
        var employment = graph.Values.Single(project => project.Name == "A.Square.InternalSystem.Employment.Application");
        Assert.DoesNotContain(
            employment.References,
            reference => graph[reference].Name == "A.Square.InternalSystem.Persistence");
    }

    [Fact]
    public void Employment_portal_module_does_not_reference_central_persistence_and_host_references_api()
    {
        var graph = LoadProductionGraph();
        foreach (var projectName in new[]
                 {
                     "A.Square.InternalSystem.EmploymentPortal.Api",
                     "A.Square.InternalSystem.EmploymentPortal.Application",
                     "A.Square.InternalSystem.EmploymentPortal.Domain",
                     "A.Square.InternalSystem.EmploymentPortal.Infrastructure",
                 })
        {
            var project = graph.Values.Single(candidate => candidate.Name == projectName);
            Assert.DoesNotContain(
                project.References,
                reference => graph[reference].Name == "A.Square.InternalSystem.Persistence");
        }

        var host = graph.Values.Single(project => project.Name == "A.Square.InternalSystem.Host");
        Assert.Contains(
            host.References,
            reference => graph[reference].Name == "A.Square.InternalSystem.EmploymentPortal.Api");
    }

    [Fact]
    public void Identity_link_request_contract_has_only_approved_production_consumers()
    {
        var assemblies = LoadProductionAssemblies(LoadProductionGraph());
        var consumers = FindAssembliesReferencingType(
            assemblies,
            typeof(IEmployeeIdentityLinkRequestService));
        Assert.DoesNotContain(consumers, assembly => !IsApprovedIdentityRequestConsumer(assembly.GetName().Name!));

        Assert.False(IsApprovedIdentityRequestConsumer("A.Square.InternalSystem.Organization.Application"));
        Assert.True(IsApprovedIdentityRequestConsumer("A.Square.InternalSystem.Authentication.Infrastructure"));
        Assert.True(IsApprovedIdentityRequestConsumer("A.Square.InternalSystem.Employment.Application"));
        Assert.Contains(
            typeof(FoundationArchitectureTests).Assembly,
            FindAssembliesReferencingType(
                [typeof(FoundationArchitectureTests).Assembly],
                typeof(IEmployeeIdentityLinkRequestService)));
    }

    [Fact]
    public void Identity_link_query_contract_has_only_approved_production_consumers()
    {
        var assemblies = LoadProductionAssemblies(LoadProductionGraph());
        var consumers = FindAssembliesReferencingType(
            assemblies,
            typeof(IEmployeeIdentityLinkQueryService));
        Assert.DoesNotContain(consumers, assembly => !IsApprovedIdentityQueryConsumer(assembly.GetName().Name!));

        Assert.True(IsApprovedIdentityQueryConsumer("A.Square.InternalSystem.Persistence"));
        Assert.True(IsApprovedIdentityQueryConsumer("A.Square.InternalSystem.EmploymentPortal.Application"));
        Assert.False(IsApprovedIdentityQueryConsumer("A.Square.InternalSystem.Employment.Application"));
        Assert.False(IsApprovedIdentityQueryConsumer("A.Square.InternalSystem.Organization.Application"));
    }

    [Fact]
    public void Employee_has_no_job_title_and_production_sources_declare_no_password_or_secret_fields()
    {
        Assert.DoesNotContain(
            typeof(Employee).GetProperties(),
            property => property.Name.Equals("JobTitle", StringComparison.OrdinalIgnoreCase));
        Assert.Empty(FindTypeDeclarations(
            ProductionSources().Where(source => !IsIdentityCredentialHashingSource(source.Key))
                .ToDictionary(source => source.Key, source => source.Value, StringComparer.OrdinalIgnoreCase),
            SecretFieldDeclaration()));

        Assert.DoesNotContain(LoadProductionAssemblies(LoadProductionGraph())
            .SelectMany(GetLoadableTypes)
            .Where(type => !type.IsEnum && !AllowsIdentitySecretMembers(type))
            .SelectMany(type => type.GetMembers(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static)),
            member => SecretMemberName().IsMatch(member.Name));
    }

    [Fact]
    public void Competing_ef_artifact_detection_uses_compiled_assignability_and_cycle_detection_is_effective()
    {
        var syntheticAssembly = typeof(SyntheticIndirectContext).Assembly;
        Assert.Contains(typeof(SyntheticIndirectContext), FindConcreteDerivedTypes([syntheticAssembly], typeof(DbContext)));
        Assert.Contains(typeof(SyntheticMigration), FindConcreteDerivedTypes([syntheticAssembly], typeof(Migration)));
        Assert.Contains(typeof(SyntheticSnapshot), FindConcreteDerivedTypes([syntheticAssembly], typeof(ModelSnapshot)));

        var graph = new Dictionary<string, ProjectNode>(StringComparer.OrdinalIgnoreCase)
        {
            ["A"] = new("A", "A", ["B"], [], [], [], []),
            ["B"] = new("B", "B", ["A"], [], [], [], []),
        };
        Assert.NotEmpty(FindCycles(graph));
    }

    [Fact]
    public void Project_reference_resolver_normalizes_windows_and_mixed_separators()
    {
        var projectDirectory = Path.Combine(Path.GetTempPath(), "a-square", "src", "Host");
        var projectPath = Path.Combine(projectDirectory, "Host.csproj");
        var expected = CanonicalizeProjectPath(Path.Combine(projectDirectory, "..", "Target", "Target.csproj"));

        var windowsStyle = ResolveProjectReference(projectPath, @"..\Target\Target.csproj");
        var mixedStyle = ResolveProjectReference(projectPath, @"../Target\Target.csproj");

        Assert.True(ProjectPathComparer.Equals(expected, windowsStyle));
        Assert.True(ProjectPathComparer.Equals(expected, mixedStyle));
        if (!OperatingSystem.IsWindows())
        {
            Assert.DoesNotContain('\\', windowsStyle);
            Assert.DoesNotContain('\\', mixedStyle);
        }
    }

    private const string TestContributorOrderAnnotation = "Test:ContributorOrder";

    private static bool IsOuterLayer(string name) =>
        name.Contains("Infrastructure", StringComparison.Ordinal) ||
        name.EndsWith(".Api", StringComparison.Ordinal) ||
        name.EndsWith(".Host", StringComparison.Ordinal) ||
        name.EndsWith(".Persistence", StringComparison.Ordinal);

    private static bool IsFrameworkDependency(string name) =>
        name.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal) ||
        name.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal) ||
        name.StartsWith("Npgsql", StringComparison.Ordinal) ||
        name.Equals("Microsoft.NET.Sdk.Web", StringComparison.Ordinal);

    /// <summary>
    /// D-028: the no-secrets rule used to exempt the whole Identity module. It now exempts only the namespaces that
    /// hash, hold or carry credentials: the hashing and token code, the credential and token/secret-hash records, and the
    /// wire contracts that accept a password, an MFA code or a session token. Everything else in Identity (workers and
    /// machine-client authentication, MFA enrollment, audit, directory and unit-of-work code, EF configuration,
    /// activation validation...) must satisfy the same no-secret-member rule as every other module.
    /// </summary>
    private static readonly string[] IdentityCredentialNamespaces =
    [
        // hashing, token generation and proofs
        "A.Square.InternalSystem.Identity.Infrastructure.Security",
        // credential record (password hash) and other hash-holding records
        "A.Square.InternalSystem.Identity.Domain.Credentials",
        // flows and ports that accept passwords, MFA codes and session tokens
        "A.Square.InternalSystem.Identity.Application.Passwords",
        "A.Square.InternalSystem.Identity.Application.Authentication",
        "A.Square.InternalSystem.Identity.Application.Sessions",
        "A.Square.InternalSystem.Identity.Application.Activation.CompleteActivation",
        "A.Square.InternalSystem.Identity.Application.Mfa.Challenge",
        "A.Square.InternalSystem.Identity.Application.Mfa.DisableMfa",
        "A.Square.InternalSystem.Identity.Application.Ports",
        // CMS access: hash-only opening tokens and the CMS-scoped access token handed to the BFF
        "A.Square.InternalSystem.Identity.Domain.CmsAccess",
        "A.Square.InternalSystem.Identity.Application.CmsAccess",
        "A.Square.InternalSystem.Identity.Infrastructure.CmsAccess",
        // HTTP contracts and the browser-session cookie handler
        "A.Square.InternalSystem.Identity.Api.Controllers",
        "A.Square.InternalSystem.Identity.Api.Requests",
        // development seeding fixtures and session-token stores
        "A.Square.InternalSystem.Identity.Infrastructure.Persistence.Seeding",
        "A.Square.InternalSystem.Identity.Infrastructure.Persistence.Stores",
    ];

    /// <summary>Namespaces matched exactly (not by prefix): the assembly-root types that name cookies and tokens.</summary>
    private static readonly string[] IdentityCredentialRootNamespaces =
    [
        "A.Square.InternalSystem.Identity.Application",
        "A.Square.InternalSystem.Identity.Infrastructure",
    ];

    private static bool IsIdentityCredentialNamespace(string? typeNamespace) =>
        typeNamespace is not null &&
        (IdentityCredentialRootNamespaces.Contains(typeNamespace, StringComparer.Ordinal) ||
         IdentityCredentialNamespaces.Any(prefix =>
             typeNamespace.Equals(prefix, StringComparison.Ordinal) ||
             typeNamespace.StartsWith(prefix + ".", StringComparison.Ordinal)));

    private static bool AllowsIdentitySecretMembers(Type type)
    {
        if (IsIdentityCredentialNamespace(type.Namespace))
        {
            return true;
        }

        if (!string.Equals(type.Assembly.GetName().Name, "A.Square.InternalSystem.Persistence", StringComparison.Ordinal))
        {
            return false;
        }

        return string.Equals(type.Namespace, "A.Square.InternalSystem.Persistence.Migrations", StringComparison.Ordinal) ||
               type.IsDefined(typeof(System.Runtime.CompilerServices.CompilerGeneratedAttribute), inherit: false) ||
               type.Name.Contains("AnonymousType", StringComparison.Ordinal) ||
               type.Name.StartsWith("<>", StringComparison.Ordinal);
    }

    /// <summary>Identity source directories/files with token- or secret-hash declarations (the same credential namespaces).</summary>
    private static readonly string[] IdentityCredentialSourcePaths =
    [
        "A.Square.InternalSystem.Identity.Infrastructure/Security/",
        "A.Square.InternalSystem.Identity.Domain/Credentials/",
        "A.Square.InternalSystem.Identity.Domain/Activation/",
        "A.Square.InternalSystem.Identity.Domain/CmsAccess/",
        "A.Square.InternalSystem.Identity.Domain/MachineClients/",
        "A.Square.InternalSystem.Identity.Domain/Mfa/",
        "A.Square.InternalSystem.Identity.Domain/PasswordReset/",
        "A.Square.InternalSystem.Identity.Domain/Workers/",
        "A.Square.InternalSystem.Identity.Application/Passwords/",
        "A.Square.InternalSystem.Identity.Application/Employees/SessionSupport.cs",
        "A.Square.InternalSystem.Identity.Api/Controllers/BrowserSessionController.cs",
    ];

    private static bool IsIdentityCredentialHashingSource(string path)
    {
        var normalized = path.Replace('\\', '/');
        return IdentityCredentialSourcePaths.Any(relative =>
            normalized.Contains($"/Modules/Identity/{relative}", StringComparison.Ordinal));
    }

    private static bool IsApprovedIdentityRequestConsumer(string assemblyName) =>
        assemblyName.Equals("A.Square.InternalSystem.Persistence", StringComparison.Ordinal) ||
        assemblyName.StartsWith("A.Square.InternalSystem.Authentication.", StringComparison.Ordinal) ||
        assemblyName.StartsWith("A.Square.InternalSystem.Employment.", StringComparison.Ordinal);

    private static bool IsApprovedIdentityQueryConsumer(string assemblyName) =>
        assemblyName.Equals("A.Square.InternalSystem.Persistence", StringComparison.Ordinal) ||
        assemblyName.StartsWith("A.Square.InternalSystem.EmploymentPortal.", StringComparison.Ordinal);

    private static Dictionary<string, ProjectNode> LoadProductionGraph()
    {
        var root = Path.Combine(FindRepositoryRoot(), "src");
        var files = Directory.GetFiles(root, "*.csproj", SearchOption.AllDirectories)
            .Select(CanonicalizeProjectPath)
            .ToArray();
        var paths = files.ToHashSet(ProjectPathComparer);
        return files.ToDictionary(
            path => path,
            path =>
            {
                var document = XDocument.Load(path);
                var references = document.Descendants("ProjectReference")
                    .Select(reference => reference.Attribute("Include")?.Value)
                    .Where(value => value is not null)
                    .Select(value => ResolveProjectReference(path, value!))
                    .ToArray();
                Assert.All(references, reference => Assert.True(
                    paths.Contains(reference),
                    $"Resolved production ProjectReference '{reference}' from '{path}' was not discovered."));
                var packages = ReadIncludes(document, "PackageReference");
                var frameworkReferences = ReadIncludes(document, "FrameworkReference");
                var assemblyReferences = ReadIncludes(document, "Reference");
                var sdks = document.Root?.Attribute("Sdk")?.Value.Split(';', StringSplitOptions.RemoveEmptyEntries) ?? [];
                sdks = sdks.Concat(document.Descendants("Sdk")
                        .Select(sdk => sdk.Attribute("Name")?.Value)
                        .Where(value => value is not null)
                        .Cast<string>())
                    .ToArray();
                return new ProjectNode(
                    Path.GetFileNameWithoutExtension(path),
                    path,
                    references,
                    packages,
                    frameworkReferences,
                    assemblyReferences,
                    sdks);
            },
            ProjectPathComparer);
    }

    private static string ResolveProjectReference(string projectPath, string referencePath)
    {
        var projectDirectory = Path.GetDirectoryName(projectPath)
            ?? throw new InvalidOperationException($"Project directory was not found for '{projectPath}'.");
        var normalizedReference = referencePath
            .Replace('\\', Path.DirectorySeparatorChar)
            .Replace('/', Path.DirectorySeparatorChar);
        return CanonicalizeProjectPath(Path.Combine(projectDirectory, normalizedReference));
    }

    private static string CanonicalizeProjectPath(string path) => Path.GetFullPath(path);

    private static StringComparer ProjectPathComparer =>
        OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    private static string[] ReadIncludes(XDocument document, string elementName) =>
        document.Descendants(elementName)
            .Select(reference => reference.Attribute("Include")?.Value)
            .Where(value => value is not null)
            .Cast<string>()
            .ToArray();

    private static IReadOnlyList<Assembly> LoadProductionAssemblies(IReadOnlyDictionary<string, ProjectNode> graph)
    {
        EnsureProductionDependencyResolver(graph);

        var outputDirectory = new DirectoryInfo(AppContext.BaseDirectory);
        var targetFramework = outputDirectory.Name;
        var configuration = outputDirectory.Parent?.Name ?? throw new InvalidOperationException("Build configuration was not found.");
        var loaded = AssemblyLoadContext.Default.Assemblies
            .Where(assembly => !assembly.IsDynamic)
            .ToDictionary(assembly => assembly.GetName().Name!, StringComparer.Ordinal);
        var result = new List<Assembly>();

        foreach (var project in graph.Values.OrderBy(project => project.Name, StringComparer.Ordinal))
        {
            if (!loaded.TryGetValue(project.Name, out var assembly))
            {
                var assemblyPath = Path.Combine(
                    Path.GetDirectoryName(project.Path)!,
                    "bin",
                    configuration,
                    targetFramework,
                    $"{project.Name}.dll");
                Assert.True(File.Exists(assemblyPath), $"Production assembly was not built: {assemblyPath}");
                assembly = AssemblyLoadContext.Default.LoadFromAssemblyPath(assemblyPath);
                loaded.Add(project.Name, assembly);
            }

            result.Add(assembly);
        }

        return result;
    }

    private static int _productionDependencyResolverRegistered;

    private static void EnsureProductionDependencyResolver(IReadOnlyDictionary<string, ProjectNode> graph)
    {
        if (Interlocked.Exchange(ref _productionDependencyResolverRegistered, 1) == 1)
        {
            return;
        }

        var probeDirectories = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            AppContext.BaseDirectory,
        };

        var outputDirectory = new DirectoryInfo(AppContext.BaseDirectory);
        var targetFramework = outputDirectory.Name;
        var configuration = outputDirectory.Parent?.Name;
        if (configuration is not null)
        {
            foreach (var project in graph.Values)
            {
                var directory = Path.Combine(
                    Path.GetDirectoryName(project.Path)!,
                    "bin",
                    configuration,
                    targetFramework);
                if (Directory.Exists(directory))
                {
                    probeDirectories.Add(directory);
                }
            }
        }

        AssemblyLoadContext.Default.Resolving += (_, assemblyName) =>
        {
            if (string.IsNullOrEmpty(assemblyName.Name))
            {
                return null;
            }

            foreach (var directory in probeDirectories)
            {
                var candidate = Path.Combine(directory, $"{assemblyName.Name}.dll");
                if (File.Exists(candidate))
                {
                    return AssemblyLoadContext.Default.LoadFromAssemblyPath(candidate);
                }
            }

            return null;
        };
    }

    private static IReadOnlyList<Type> FindConcreteDerivedTypes(IEnumerable<Assembly> assemblies, Type baseType) =>
        assemblies.SelectMany(GetLoadableTypes)
            .Where(type => type != baseType && !type.IsAbstract && baseType.IsAssignableFrom(type))
            .ToArray();

    private static IEnumerable<Type> GetLoadableTypes(Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException exception)
        {
            throw new InvalidOperationException(
                $"Every production type must load from {assembly.GetName().Name}.",
                exception);
        }
    }

    private static IReadOnlyList<Assembly> FindAssembliesReferencingType(
        IEnumerable<Assembly> assemblies,
        Type referencedType)
    {
        var result = new List<Assembly>();
        foreach (var assembly in assemblies.Where(assembly => !string.IsNullOrWhiteSpace(assembly.Location)))
        {
            using var stream = File.OpenRead(assembly.Location);
            using var peReader = new PEReader(stream);
            var metadata = peReader.GetMetadataReader();
            if (metadata.TypeReferences.Any(handle =>
                {
                    var reference = metadata.GetTypeReference(handle);
                    return metadata.GetString(reference.Namespace) == referencedType.Namespace &&
                           metadata.GetString(reference.Name) == referencedType.Name;
                }))
            {
                result.Add(assembly);
            }
        }

        return result;
    }

    private static IReadOnlyList<string> FindCycles(IReadOnlyDictionary<string, ProjectNode> graph)
    {
        var visited = new HashSet<string>(ProjectPathComparer);
        var active = new HashSet<string>(ProjectPathComparer);
        var cycles = new List<string>();

        void Visit(string path)
        {
            if (active.Contains(path))
            {
                cycles.Add(path);
                return;
            }

            if (!visited.Add(path))
            {
                return;
            }

            active.Add(path);
            foreach (var reference in graph[path].References)
            {
                Visit(reference);
            }

            active.Remove(path);
        }

        foreach (var path in graph.Keys)
        {
            Visit(path);
        }

        return cycles;
    }

    private static Dictionary<string, string> ProductionSources() =>
        Directory.GetFiles(Path.Combine(FindRepositoryRoot(), "src"), "*.cs", SearchOption.AllDirectories)
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
            .ToDictionary(path => path, File.ReadAllText, StringComparer.OrdinalIgnoreCase);

    private static IReadOnlyList<string> FindTypeDeclarations(
        IReadOnlyDictionary<string, string> sources,
        Regex declaration) =>
        sources.Where(source => declaration.IsMatch(source.Value)).Select(source => source.Key).ToArray();

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "A.Square.InternalSystem.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("Repository root was not found.");
    }

    private static void AppendContributorOrder(ModelBuilder modelBuilder, string value)
    {
        var existing = modelBuilder.Model.FindAnnotation(TestContributorOrderAnnotation)?.Value as string;
        modelBuilder.Model.SetAnnotation(
            TestContributorOrderAnnotation,
            string.IsNullOrEmpty(existing) ? value : $"{existing},{value}");
    }

    private sealed record ProjectNode(
        string Name,
        string Path,
        string[] References,
        string[] Packages,
        string[] FrameworkReferences,
        string[] AssemblyReferences,
        string[] Sdks);

    private sealed class ATestModelContributor : IInternalModelConfigurationContributor
    {
        public void Configure(ModelBuilder modelBuilder) => AppendContributorOrder(modelBuilder, "A");
    }

    private sealed class ZTestModelContributor : IInternalModelConfigurationContributor
    {
        public void Configure(ModelBuilder modelBuilder) => AppendContributorOrder(modelBuilder, "Z");
    }

    private abstract class SyntheticContextBase(DbContextOptions options) : DbContext(options);

    private sealed class SyntheticIndirectContext()
        : SyntheticContextBase(new DbContextOptionsBuilder().Options);

    private sealed class SyntheticMigration : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }

    private sealed class SyntheticSnapshot : ModelSnapshot
    {
        protected override void BuildModel(ModelBuilder modelBuilder)
        {
        }
    }

    private sealed class UnauthorizedIdentityRequestConsumer(IEmployeeIdentityLinkRequestService requests)
    {
        public IEmployeeIdentityLinkRequestService Requests { get; } = requests;
    }

    [GeneratedRegex(@"\b(?:password|password_hash|pwd|passphrase|token|access_token|refresh_token|secret|client_secret|api_key|private_key|credential|authorization|cookie|session|connection_string)\w*\s*\{", RegexOptions.IgnoreCase)]
    private static partial Regex SecretFieldDeclaration();

    [GeneratedRegex("Password|PasswordHash|AccessToken|RefreshToken|ClientSecret|ApiKey|PrivateKey", RegexOptions.IgnoreCase)]
    private static partial Regex SecretMemberName();
}
