using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Employment.Application;
using A.Square.InternalSystem.Persistence;
using A.Square.InternalSystem.Profiles.Application;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace A.Square.InternalSystem.PostgreSqlIntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class CompanyWorkforceBootstrapTests(PostgreSqlFixture fixture) : IAsyncLifetime
{
    private PostgreSqlTestDatabase _testDatabase = null!;

    public async ValueTask InitializeAsync() =>
        _testDatabase = await fixture.CreateTestDatabaseAsync(TestContext.Current.CancellationToken);

    public ValueTask DisposeAsync() =>
        _testDatabase is null ? ValueTask.CompletedTask : _testDatabase.DisposeAsync();

    [Fact]
    public async Task Apply_is_idempotent_and_dry_run_rolls_back()
    {
        await using var database = _testDatabase.CreateDbContext();
        var environment = new FakeHostEnvironment(Environments.Development);
        var service = new DatabaseCompanyWorkforceBootstrapService(
            database,
            new DatabaseEmployeeProfileProvisioningService(database),
            environment);

        var manifest = LoadExampleManifest();
        var dryRun = await service.ExecuteAsync(manifest, CompanyBootstrapMode.DryRun, TestContext.Current.CancellationToken);
        Assert.Equal(CompanyBootstrapOutcomeKind.Success, dryRun.Outcome);
        Assert.Equal(0, await database.Employees.CountAsync(TestContext.Current.CancellationToken));

        var apply = await service.ExecuteAsync(manifest, CompanyBootstrapMode.Apply, TestContext.Current.CancellationToken);
        Assert.Equal(CompanyBootstrapOutcomeKind.Success, apply.Outcome);
        Assert.Equal(2, await database.Employees.CountAsync(TestContext.Current.CancellationToken));
        Assert.Equal(2, await database.EmployeeProfiles.CountAsync(TestContext.Current.CancellationToken));
        Assert.Equal(2, await database.EmployeeStatusHistory.CountAsync(TestContext.Current.CancellationToken));

        var employeeCount = await database.Employees.CountAsync(TestContext.Current.CancellationToken);
        var historyCount = await database.EmployeeStatusHistory.CountAsync(TestContext.Current.CancellationToken);
        var auditCount = await database.SharedAuditEvents.CountAsync(TestContext.Current.CancellationToken);
        var tokens = await database.Employees.AsNoTracking()
            .OrderBy(employee => employee.EmployeeNumber)
            .Select(employee => employee.RowVersion)
            .ToListAsync(TestContext.Current.CancellationToken);

        var rerun = await service.ExecuteAsync(manifest, CompanyBootstrapMode.Apply, TestContext.Current.CancellationToken);
        Assert.True(
            rerun.Outcome == CompanyBootstrapOutcomeKind.Success,
            string.Join("; ", rerun.Issues.Select(issue => $"{issue.Path}:{issue.Message}")) + " | " + rerun.Summary);
        Assert.Equal(0, rerun.CreatedCount);
        Assert.Equal(2, rerun.MatchedCount);
        Assert.Equal(employeeCount, await database.Employees.CountAsync(TestContext.Current.CancellationToken));
        Assert.Equal(historyCount, await database.EmployeeStatusHistory.CountAsync(TestContext.Current.CancellationToken));
        Assert.Equal(auditCount, await database.SharedAuditEvents.CountAsync(TestContext.Current.CancellationToken));
        var rerunTokens = await database.Employees.AsNoTracking()
            .OrderBy(employee => employee.EmployeeNumber)
            .Select(employee => employee.RowVersion)
            .ToListAsync(TestContext.Current.CancellationToken);
        Assert.Equal(tokens, rerunTokens);
    }

    [Fact]
    public async Task Drift_in_display_name_fails_closed()
    {
        await using var database = _testDatabase.CreateDbContext();
        var service = CreateService(database);
        var manifest = LoadExampleManifest();
        Assert.Equal(
            CompanyBootstrapOutcomeKind.Success,
            (await service.ExecuteAsync(manifest, CompanyBootstrapMode.Apply, TestContext.Current.CancellationToken)).Outcome);

        var drifted = CloneWithDisplayName(manifest, "Changed Name");
        var result = await service.ExecuteAsync(drifted, CompanyBootstrapMode.Apply, TestContext.Current.CancellationToken);
        Assert.Equal(CompanyBootstrapOutcomeKind.DriftConflict, result.Outcome);
    }

    [Fact]
    public async Task First_ceo_failure_rolls_back_partial_graph()
    {
        await using var database = _testDatabase.CreateDbContext();
        var service = new DatabaseCompanyWorkforceBootstrapService(
            database,
            new ThrowingProfileProvisioning(),
            new FakeHostEnvironment(Environments.Development));
        var result = await service.ExecuteAsync(
            LoadExampleManifest(),
            CompanyBootstrapMode.Apply,
            TestContext.Current.CancellationToken);
        Assert.Equal(CompanyBootstrapOutcomeKind.UnexpectedFailure, result.Outcome);
        Assert.Equal(0, await database.Employees.CountAsync(TestContext.Current.CancellationToken));
        Assert.Equal(0, await database.EmployeeStatusHistory.CountAsync(TestContext.Current.CancellationToken));
        Assert.Equal(0, await database.EmployeeProfiles.CountAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Production_environment_refuses_mutating_modes()
    {
        await using var database = _testDatabase.CreateDbContext();
        var service = new DatabaseCompanyWorkforceBootstrapService(
            database,
            new DatabaseEmployeeProfileProvisioningService(database),
            new FakeHostEnvironment(Environments.Production));
        var manifest = LoadExampleManifest();
        var result = await service.ExecuteAsync(manifest, CompanyBootstrapMode.Apply, TestContext.Current.CancellationToken);
        Assert.Equal(CompanyBootstrapOutcomeKind.EnvironmentRefused, result.Outcome);
        Assert.Equal(0, await database.Employees.CountAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Validate_only_writes_nothing()
    {
        await using var database = _testDatabase.CreateDbContext();
        var service = CreateService(database);
        var result = await service.ExecuteAsync(
            LoadExampleManifest(),
            CompanyBootstrapMode.ValidateOnly,
            TestContext.Current.CancellationToken);
        Assert.Equal(CompanyBootstrapOutcomeKind.Success, result.Outcome);
        Assert.Equal(0, await database.Employees.CountAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Concurrent_bootstrap_uses_transaction_advisory_lock()
    {
        var connectionString = _testDatabase.ConnectionString;
        await using var first = CreateContext(connectionString);
        await using var second = CreateContext(connectionString);
        var manifest = LoadExampleManifest();

        await using var firstTx = await first.Database.BeginTransactionAsync(TestContext.Current.CancellationToken);
        Assert.True(await TryLockAsync(first, TestContext.Current.CancellationToken));

        await using var secondTx = await second.Database.BeginTransactionAsync(TestContext.Current.CancellationToken);
        Assert.False(await TryLockAsync(second, TestContext.Current.CancellationToken));

        await firstTx.RollbackAsync(TestContext.Current.CancellationToken);
        Assert.True(await TryLockAsync(second, TestContext.Current.CancellationToken));
        await secondTx.RollbackAsync(TestContext.Current.CancellationToken);

        var service = CreateService(first);
        var apply = await service.ExecuteAsync(manifest, CompanyBootstrapMode.Apply, TestContext.Current.CancellationToken);
        Assert.Equal(CompanyBootstrapOutcomeKind.Success, apply.Outcome);
    }

    [Fact]
    public async Task Identity_link_phase_reports_partial_completion_without_secrets()
    {
        await using var database = _testDatabase.CreateDbContext();
        var environment = new FakeHostEnvironment(Environments.Development);
        var workforce = CreateService(database, environment);
        var manifest = LoadExampleManifestWithIdentityLink();
        Assert.Equal(
            CompanyBootstrapOutcomeKind.Success,
            (await workforce.ExecuteAsync(manifest, CompanyBootstrapMode.Apply, TestContext.Current.CancellationToken)).Outcome);

        var identity = new DatabaseCompanyIdentityLinkBootstrapService(
            database,
            new DatabaseEmployeeIdentityLinkRequestService(database),
            environment);
        var first = await identity.ExecuteAsync(manifest, CompanyBootstrapMode.Apply, TestContext.Current.CancellationToken);
        Assert.Equal(CompanyBootstrapOutcomeKind.Success, first.Outcome);

        var conflictManifest = LoadExampleManifestWithIdentityLink(subject: "different-subject");
        var partial = await identity.ExecuteAsync(conflictManifest, CompanyBootstrapMode.Apply, TestContext.Current.CancellationToken);
        Assert.Equal(CompanyBootstrapOutcomeKind.PartialCompletion, partial.Outcome);
        Assert.DoesNotContain(partial.Issues, issue => issue.Message.Contains("secret", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Development_sample_seed_is_marker_idempotent_and_writes_audit()
    {
        await using var database = _testDatabase.CreateDbContext();
        var environment = new FakeHostEnvironment(Environments.Development);
        var workforce = CreateService(database, environment);
        Assert.Equal(
            CompanyBootstrapOutcomeKind.Success,
            (await workforce.ExecuteAsync(LoadExampleManifest(), CompanyBootstrapMode.Apply, TestContext.Current.CancellationToken)).Outcome);

        var sample = new DatabaseDevelopmentSampleDataService(
            database,
            new DatabaseCalendarCommandService(database, new SharedAuditEventWriter(database), TimeProvider.System),
            new SharedAuditEventWriter(database),
            TimeProvider.System,
            environment);

        var first = await sample.SeedAsync(TestContext.Current.CancellationToken);
        Assert.Equal(CompanyBootstrapOutcomeKind.Success, first.Outcome);
        Assert.True(first.CreatedCount > 0);
        Assert.Contains(
            await database.CalendarEntries.AsNoTracking().Select(entry => entry.Title).ToListAsync(TestContext.Current.CancellationToken),
            title => title.StartsWith(CompanyBootstrapConstants.DevSampleMarker, StringComparison.Ordinal));
        Assert.True(await database.SharedAuditEvents.CountAsync(TestContext.Current.CancellationToken) > 0);

        var second = await sample.SeedAsync(TestContext.Current.CancellationToken);
        Assert.Equal(CompanyBootstrapOutcomeKind.Success, second.Outcome);
        Assert.Equal(0, second.CreatedCount);
    }

    private static DatabaseCompanyWorkforceBootstrapService CreateService(
        InternalSystemDbContext database,
        IHostEnvironment? environment = null) =>
        new(
            database,
            new DatabaseEmployeeProfileProvisioningService(database),
            environment ?? new FakeHostEnvironment(Environments.Development));

    private static InternalSystemDbContext CreateContext(string connectionString)
    {
        var options = new DbContextOptionsBuilder<InternalSystemDbContext>()
            .UseNpgsql(connectionString, npgsql =>
            {
                npgsql.MigrationsAssembly(typeof(InternalSystemDbContext).Assembly.FullName);
                npgsql.MigrationsHistoryTable("__ef_migrations_history", "internal");
            })
            .Options;
        return new InternalSystemDbContext(options, InternalModelConfigurationCatalog.CreateApprovedContributors());
    }

    private static async Task<bool> TryLockAsync(InternalSystemDbContext database, CancellationToken cancellationToken)
    {
        var connection = database.Database.GetDbConnection();
        if (connection.State != System.Data.ConnectionState.Open)
        {
            await connection.OpenAsync(cancellationToken);
        }

        await using var command = connection.CreateCommand();
        command.Transaction = database.Database.CurrentTransaction?.GetDbTransaction();
        command.CommandText = "SELECT pg_try_advisory_xact_lock(@key)";
        var parameter = command.CreateParameter();
        parameter.ParameterName = "key";
        parameter.Value = BootstrapEnvironmentGuard.WorkforceAdvisoryLockKey;
        command.Parameters.Add(parameter);
        return await command.ExecuteScalarAsync(cancellationToken) is true;
    }

    private static CompanyManifest LoadExampleManifest()
    {
        var path = FindExampleManifestPath();
        var (manifest, issues) = CompanyManifestParser.TryParseAndValidateStructure(File.ReadAllText(path));
        Assert.Empty(issues);
        Assert.NotNull(manifest);
        return manifest!;
    }

    private static CompanyManifest LoadExampleManifestWithIdentityLink(string subject = "example-subject")
    {
        var manifest = LoadExampleManifest();
        return new CompanyManifest
        {
            SchemaVersion = manifest.SchemaVersion,
            CompanyCode = manifest.CompanyCode,
            Employees = manifest.Employees,
            IdentityLinks =
            [
                new CompanyManifestIdentityLink
                {
                    EmployeeId = manifest.Employees.Single(employee => employee.IsBootstrapCeo).EmployeeId,
                    Provider = "example-idp",
                    TenantId = null,
                    SubjectId = subject,
                },
            ],
        };
    }

    private static CompanyManifest CloneWithDisplayName(CompanyManifest manifest, string displayName)
    {
        var employees = manifest.Employees.Select(employee => employee.IsBootstrapCeo
            ? new CompanyManifestEmployee
            {
                EmployeeId = employee.EmployeeId,
                EmployeeNumber = employee.EmployeeNumber,
                DisplayName = displayName,
                WorkEmail = employee.WorkEmail,
                NormalizedWorkEmail = employee.NormalizedWorkEmail,
                EmploymentStatus = employee.EmploymentStatus,
                HiredAt = employee.HiredAt,
                ActivatedAt = employee.ActivatedAt,
                IsBootstrapCeo = employee.IsBootstrapCeo,
                JobAssignment = employee.JobAssignment,
                DepartmentMembership = employee.DepartmentMembership,
                RoleAssignments = employee.RoleAssignments,
                OrganizationalGroupMemberships = employee.OrganizationalGroupMemberships,
                StatusHistory = employee.StatusHistory,
                ChangeSet = employee.ChangeSet,
            }
            : employee).ToArray();
        return new CompanyManifest
        {
            SchemaVersion = manifest.SchemaVersion,
            CompanyCode = manifest.CompanyCode,
            Employees = employees,
            IdentityLinks = manifest.IdentityLinks,
        };
    }

    private static CompanyManifest BreakChangeSetOperation(CompanyManifest manifest, string operationType)
    {
        var employees = manifest.Employees.Select(employee =>
        {
            if (!employee.IsBootstrapCeo)
            {
                return employee;
            }

            return new CompanyManifestEmployee
            {
                EmployeeId = employee.EmployeeId,
                EmployeeNumber = employee.EmployeeNumber,
                DisplayName = employee.DisplayName,
                WorkEmail = employee.WorkEmail,
                NormalizedWorkEmail = employee.NormalizedWorkEmail,
                EmploymentStatus = employee.EmploymentStatus,
                HiredAt = employee.HiredAt,
                ActivatedAt = employee.ActivatedAt,
                IsBootstrapCeo = employee.IsBootstrapCeo,
                JobAssignment = employee.JobAssignment,
                DepartmentMembership = employee.DepartmentMembership,
                RoleAssignments = employee.RoleAssignments,
                OrganizationalGroupMemberships = employee.OrganizationalGroupMemberships,
                StatusHistory = employee.StatusHistory,
                ChangeSet = new CompanyManifestChangeSet
                {
                    Id = employee.ChangeSet.Id,
                    OperationType = operationType,
                    PerformedAt = employee.ChangeSet.PerformedAt,
                    Reason = employee.ChangeSet.Reason,
                },
            };
        }).ToArray();
        return new CompanyManifest
        {
            SchemaVersion = manifest.SchemaVersion,
            CompanyCode = manifest.CompanyCode,
            Employees = employees,
            IdentityLinks = manifest.IdentityLinks,
        };
    }

    private sealed class ThrowingProfileProvisioning : IEmployeeProfileProvisioningService
    {
        public Task ProvisionEmptyProfileAsync(Guid employeeId, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Forced profile provisioning failure for rollback proof.");
    }

    private static string FindExampleManifestPath()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "A.Square.InternalSystem.slnx")))
        {
            root = root.Parent;
        }

        Assert.NotNull(root);
        return Path.Combine(root!.FullName, "tools", "bootstrap", "manifests", "company.manifest.example.json");
    }

    private sealed class FakeHostEnvironment(string environmentName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;
        public string ApplicationName { get; set; } = "BootstrapTests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
