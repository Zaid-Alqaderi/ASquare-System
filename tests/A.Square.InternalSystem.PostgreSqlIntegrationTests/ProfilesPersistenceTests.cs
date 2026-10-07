using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence;
using A.Square.InternalSystem.Profiles.Application;
using A.Square.InternalSystem.Profiles.Domain;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace A.Square.InternalSystem.PostgreSqlIntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class ProfilesPersistenceTests(PostgreSqlFixture fixture) : IAsyncLifetime
{
    private PostgreSqlTestDatabase _testDatabase = null!;

    public async ValueTask InitializeAsync() =>
        _testDatabase = await fixture.CreateTestDatabaseAsync(TestContext.Current.CancellationToken);

    public ValueTask DisposeAsync() =>
        _testDatabase is null ? ValueTask.CompletedTask : _testDatabase.DisposeAsync();

    [Fact]
    public async Task Employee_profiles_schema_constraints_and_foreign_key_exist()
    {
        await using var database = _testDatabase.CreateDbContext();
        var names = await ReadSchemaObjectNames(database);
        Assert.Contains("pk_employee_profiles", names);
        Assert.Contains("fk_employee_profiles_employee", names);
        Assert.Contains("ck_employee_profiles_biography_canonical", names);
        Assert.Contains("ck_employee_profiles_work_phone", names);

        var deleteRule = await ReadSingleScalar(
            database,
            """
            SELECT r.confdeltype
            FROM pg_constraint r
            JOIN pg_class c ON c.oid = r.conrelid
            JOIN pg_namespace n ON n.oid = c.relnamespace
            WHERE n.nspname = 'internal'
              AND c.relname = 'employee_profiles'
              AND r.conname = 'fk_employee_profiles_employee'
            """);
        Assert.Equal("r", deleteRule);
    }

    [Fact]
    public async Task Upgrade_path_backfills_profiles_for_preexisting_employees()
    {
        await using var upgradeDatabase = await fixture.CreateTestDatabaseAsync(
            PostgreSqlFixture.InitialInternalFoundationMigrationId,
            TestContext.Current.CancellationToken);
        await using var database = upgradeDatabase.CreateDbContext();
        var employee = NewEmployee("Upgrade Employee");
        await PostgreSqlUpgradePathTestHelpers.InsertEmployeeForOldSchemaAsync(
            database,
            employee,
            TestContext.Current.CancellationToken);
        Assert.False(await TableExistsAsync(database, "employee_profiles"));

        await upgradeDatabase.MigrateToAsync(targetMigration: null, TestContext.Current.CancellationToken);

        await using var after = upgradeDatabase.CreateDbContext();
        var profile = await after.EmployeeProfiles.SingleAsync(
            item => item.EmployeeId == employee.Id,
            TestContext.Current.CancellationToken);
        Assert.Null(profile.ProfessionalBiography);
        Assert.Null(profile.WorkPhone);
        Assert.NotEqual(Guid.Empty, profile.RowVersion);
    }

    [Fact]
    public async Task Biography_and_phone_checks_preserve_nbsp_in_bio_and_reject_it_in_phone()
    {
        await using var database = _testDatabase.CreateDbContext();
        var employee = await SeedEmployeeWithProfileAsync(database, "Parity");
        const char nbsp = '\u00A0';

        await ExecuteAsync(
            database,
            """
            UPDATE internal.employee_profiles
            SET professional_biography = @bio
            WHERE employee_id = @id
            """,
            new NpgsqlParameter("bio", $"Hello{nbsp}world"),
            new NpgsqlParameter<Guid>("id", employee));

        await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(
            database,
            """
            UPDATE internal.employee_profiles
            SET work_phone = @phone
            WHERE employee_id = @id
            """,
            new NpgsqlParameter("phone", $"555{nbsp}1234"),
            new NpgsqlParameter<Guid>("id", employee)));

        await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(
            database,
            """
            UPDATE internal.employee_profiles
            SET professional_biography = '  padded  '
            WHERE employee_id = @id
            """,
            new NpgsqlParameter<Guid>("id", employee)));
    }

    [Fact]
    public async Task Provisioning_is_idempotent_and_keeps_one_profile()
    {
        await using var database = _testDatabase.CreateDbContext();
        var employee = NewEmployee("Provision");
        database.Employees.Add(employee);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);

        var provisioning = new DatabaseEmployeeProfileProvisioningService(database);
        await provisioning.ProvisionEmptyProfileAsync(employee.Id, TestContext.Current.CancellationToken);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        Assert.True(await database.EmployeeProfiles.AnyAsync(x => x.EmployeeId == employee.Id, TestContext.Current.CancellationToken));

        await provisioning.ProvisionEmptyProfileAsync(employee.Id, TestContext.Current.CancellationToken);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);

        Assert.Equal(
            1,
            await database.EmployeeProfiles.CountAsync(
                profile => profile.EmployeeId == employee.Id,
                TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Same_transaction_rollback_removes_employee_and_profile()
    {
        await using var database = _testDatabase.CreateDbContext();
        var employee = NewEmployee("Rollback");
        await using var transaction = await database.Database.BeginTransactionAsync(TestContext.Current.CancellationToken);
        database.Employees.Add(employee);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        await new DatabaseEmployeeProfileProvisioningService(database)
            .ProvisionEmptyProfileAsync(employee.Id, TestContext.Current.CancellationToken);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        await transaction.RollbackAsync(TestContext.Current.CancellationToken);
        database.ChangeTracker.Clear();

        Assert.False(await database.Employees.AnyAsync(x => x.Id == employee.Id, TestContext.Current.CancellationToken));
        Assert.False(await database.EmployeeProfiles.AnyAsync(x => x.EmployeeId == employee.Id, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Optimistic_concurrency_and_competing_updates_are_enforced()
    {
        await using var database = _testDatabase.CreateDbContext();
        var employeeId = await SeedEmployeeWithProfileAsync(database, "Concurrency");

        await using var first = _testDatabase.CreateDbContext();
        await using var second = _testDatabase.CreateDbContext();
        var firstProfile = await first.EmployeeProfiles.SingleAsync(x => x.EmployeeId == employeeId, TestContext.Current.CancellationToken);
        var secondProfile = await second.EmployeeProfiles.SingleAsync(x => x.EmployeeId == employeeId, TestContext.Current.CancellationToken);
        var originalVersion = firstProfile.RowVersion;
        firstProfile.ProfessionalBiography = "First";
        secondProfile.ProfessionalBiography = "Second";
        await first.SaveChangesAsync(TestContext.Current.CancellationToken);
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() =>
            second.SaveChangesAsync(TestContext.Current.CancellationToken));

        await using var verify = _testDatabase.CreateDbContext();
        var stored = await verify.EmployeeProfiles.SingleAsync(x => x.EmployeeId == employeeId, TestContext.Current.CancellationToken);
        Assert.Equal("First", stored.ProfessionalBiography);
        Assert.NotEqual(originalVersion, stored.RowVersion);
    }

    [Fact]
    public async Task Directory_projection_hides_inactive_supports_null_department_and_active_title_only()
    {
        await using var database = _testDatabase.CreateDbContext();
        var active = NewEmployee("Alpha Active");
        var inactive = NewEmployee("Beta Inactive");
        inactive.EmploymentStatus = EmploymentStatus.Deactivated;
        inactive.DeactivatedAt = DateTimeOffset.UtcNow;
        var admin = NewEmployee("Admin No Dept");
        database.Employees.AddRange(active, inactive, admin);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);

        var provisioning = new DatabaseEmployeeProfileProvisioningService(database);
        await provisioning.ProvisionEmptyProfileAsync(active.Id, TestContext.Current.CancellationToken);
        await provisioning.ProvisionEmptyProfileAsync(inactive.Id, TestContext.Current.CancellationToken);
        await provisioning.ProvisionEmptyProfileAsync(admin.Id, TestContext.Current.CancellationToken);
        database.EmployeeDepartmentMemberships.Add(NewDepartmentMembership(active.Id, active.Id));
        database.EmployeeJobAssignments.Add(NewJob(active.Id, active.Id, "Ended Title", ended: true));
        database.EmployeeJobAssignments.Add(NewJob(active.Id, active.Id, "Current Title"));
        database.EmployeeRoleAssignments.Add(NewRole(admin.Id, admin.Id, FoundationReferenceData.Roles.AdministrationId, null));
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);

        var directory = new DatabaseProfileDirectoryService(database);
        var list = await directory.ListAsync(new ProfileListQuery(1, 25, null, null), TestContext.Current.CancellationToken);
        Assert.DoesNotContain(list.Items, item => item.EmployeeId == inactive.Id);
        Assert.Contains(list.Items, item => item.EmployeeId == active.Id && item.JobTitle == "Current Title");
        Assert.Contains(list.Items, item => item.EmployeeId == admin.Id && item.Department is null);

        var detail = await directory.GetActiveAsync(active.Id, TestContext.Current.CancellationToken);
        Assert.NotNull(detail);
        Assert.Equal("Current Title", detail!.JobTitle);
        Assert.Equal(FoundationReferenceData.Departments.ItSolutionsId, detail.Department!.Id);
        Assert.Null(await directory.GetActiveAsync(inactive.Id, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Directory_search_escapes_wildcards_and_supports_pagination_sort()
    {
        await using var database = _testDatabase.CreateDbContext();
        var first = NewEmployee("Carla %Wildcard");
        var second = NewEmployee("Ben Underscore_Name");
        var third = NewEmployee("Anna Plain");
        database.Employees.AddRange(first, second, third);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        var provisioning = new DatabaseEmployeeProfileProvisioningService(database);
        foreach (var employee in new[] { first, second, third })
        {
            await provisioning.ProvisionEmptyProfileAsync(employee.Id, TestContext.Current.CancellationToken);
        }

        await database.SaveChangesAsync(TestContext.Current.CancellationToken);

        var directory = new DatabaseProfileDirectoryService(database);
        var percent = await directory.ListAsync(new ProfileListQuery(1, 25, null, "%Wildcard"), TestContext.Current.CancellationToken);
        Assert.Single(percent.Items);
        Assert.Equal(first.Id, percent.Items[0].EmployeeId);

        var underscore = await directory.ListAsync(new ProfileListQuery(1, 25, null, "Underscore_Name"), TestContext.Current.CancellationToken);
        Assert.Single(underscore.Items);
        Assert.Equal(second.Id, underscore.Items[0].EmployeeId);

        var page = await directory.ListAsync(new ProfileListQuery(1, 2, null, null), TestContext.Current.CancellationToken);
        Assert.Equal(3, page.TotalCount);
        Assert.Equal(2, page.Items.Count);
        Assert.Equal(["Anna Plain", "Ben Underscore_Name"], page.Items.Select(item => item.DisplayName).ToArray());

        var pageTwo = await directory.ListAsync(new ProfileListQuery(2, 2, null, null), TestContext.Current.CancellationToken);
        Assert.Equal(["Carla %Wildcard"], pageTwo.Items.Select(item => item.DisplayName).ToArray());
    }

    [Fact]
    public async Task Hard_delete_of_profiles_and_employees_with_profiles_is_banned()
    {
        await using var database = _testDatabase.CreateDbContext();
        var employeeId = await SeedEmployeeWithProfileAsync(database, "Delete Ban");

        var profile = await database.EmployeeProfiles.SingleAsync(x => x.EmployeeId == employeeId, TestContext.Current.CancellationToken);
        database.EmployeeProfiles.Remove(profile);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            database.SaveChangesAsync(TestContext.Current.CancellationToken));
        database.ChangeTracker.Clear();

        // Profiles are not independently append-only at the SQL layer; employee hard-delete remains RESTRICTED.
        await Assert.ThrowsAsync<PostgresException>(() =>
            database.Database.ExecuteSqlInterpolatedAsync(
                $"DELETE FROM internal.employees WHERE id = {employeeId}",
                TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Stale_row_version_with_value_equivalent_body_returns_concurrency_conflict()
    {
        await using var database = _testDatabase.CreateDbContext();
        var employeeId = await SeedEmployeeWithProfileAsync(database, "Stale Equivalent");
        var updates = CreateUpdateService(database);

        var original = await database.EmployeeProfiles.SingleAsync(
            item => item.EmployeeId == employeeId,
            TestContext.Current.CancellationToken);
        var staleVersion = original.RowVersion;

        var first = await updates.UpdateSelfAsync(
            employeeId,
            new ProfilePatchDocument
            {
                ProfessionalBiography = OptionalPatchString.FromString("Stable value"),
                WorkPhone = OptionalPatchString.FromString("+15559876543"),
                RowVersion = staleVersion,
            },
            TestContext.Current.CancellationToken);
        Assert.IsType<ProfileUpdateResult.Success>(first);

        await using var afterFirst = _testDatabase.CreateDbContext();
        var current = await afterFirst.EmployeeProfiles.AsNoTracking().SingleAsync(
            item => item.EmployeeId == employeeId,
            TestContext.Current.CancellationToken);
        var auditCount = await afterFirst.SharedAuditEvents.CountAsync(
            item => item.ResourceId == employeeId,
            TestContext.Current.CancellationToken);

        var staleUpdates = CreateUpdateService(afterFirst);
        var staleEquivalent = await staleUpdates.UpdateSelfAsync(
            employeeId,
            new ProfilePatchDocument
            {
                ProfessionalBiography = OptionalPatchString.FromString("  Stable value  "),
                WorkPhone = OptionalPatchString.FromString("+15559876543"),
                RowVersion = staleVersion,
            },
            TestContext.Current.CancellationToken);
        Assert.IsType<ProfileUpdateResult.ConcurrencyConflict>(staleEquivalent);

        await using var verify = _testDatabase.CreateDbContext();
        var stored = await verify.EmployeeProfiles.AsNoTracking().SingleAsync(
            item => item.EmployeeId == employeeId,
            TestContext.Current.CancellationToken);
        Assert.Equal(current.ProfessionalBiography, stored.ProfessionalBiography);
        Assert.Equal(current.WorkPhone, stored.WorkPhone);
        Assert.Equal(current.UpdatedAt, stored.UpdatedAt);
        Assert.Equal(current.RowVersion, stored.RowVersion);
        Assert.Equal(
            auditCount,
            await verify.SharedAuditEvents.CountAsync(
                item => item.ResourceId == employeeId,
                TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Profile_update_rolls_back_when_audit_insert_fails_at_database()
    {
        await using var setup = _testDatabase.CreateDbContext();
        var employeeId = await SeedEmployeeWithProfileAsync(setup, "Atomic Failure");
        var seedUpdates = CreateUpdateService(setup);
        var seeded = await seedUpdates.UpdateSelfAsync(
            employeeId,
            new ProfilePatchDocument
            {
                ProfessionalBiography = OptionalPatchString.FromString("Original bio"),
                WorkPhone = OptionalPatchString.FromString("+15551112222"),
                RowVersion = (await setup.EmployeeProfiles.SingleAsync(
                    item => item.EmployeeId == employeeId,
                    TestContext.Current.CancellationToken)).RowVersion,
            },
            TestContext.Current.CancellationToken);
        Assert.IsType<ProfileUpdateResult.Success>(seeded);

        await using var beforeContext = _testDatabase.CreateDbContext();
        var before = await beforeContext.EmployeeProfiles.AsNoTracking().SingleAsync(
            item => item.EmployeeId == employeeId,
            TestContext.Current.CancellationToken);
        var auditCountBefore = await beforeContext.SharedAuditEvents.CountAsync(
            item => item.ResourceId == employeeId,
            TestContext.Current.CancellationToken);

        await InstallAuditInsertFailureTriggerAsync(beforeContext);
        try
        {
            await using var mutateContext = _testDatabase.CreateDbContext();
            var updates = CreateUpdateService(mutateContext);
            var exception = await Assert.ThrowsAnyAsync<Exception>(() =>
                updates.UpdateSelfAsync(
                    employeeId,
                    new ProfilePatchDocument
                    {
                        ProfessionalBiography = OptionalPatchString.FromString("Should roll back"),
                        WorkPhone = OptionalPatchString.FromString("+15553334444"),
                        RowVersion = before.RowVersion,
                    },
                    TestContext.Current.CancellationToken));
            Assert.Contains("test_fail_shared_audit_insert", exception.ToString(), StringComparison.Ordinal);
        }
        finally
        {
            await using var cleanup = _testDatabase.CreateDbContext();
            await RemoveAuditInsertFailureTriggerAsync(cleanup);
        }

        await using var verify = _testDatabase.CreateDbContext();
        var after = await verify.EmployeeProfiles.AsNoTracking().SingleAsync(
            item => item.EmployeeId == employeeId,
            TestContext.Current.CancellationToken);
        Assert.Equal(before.ProfessionalBiography, after.ProfessionalBiography);
        Assert.Equal(before.WorkPhone, after.WorkPhone);
        Assert.Equal(before.UpdatedAt, after.UpdatedAt);
        Assert.Equal(before.RowVersion, after.RowVersion);
        Assert.Equal(
            auditCountBefore,
            await verify.SharedAuditEvents.CountAsync(
                item => item.ResourceId == employeeId,
                TestContext.Current.CancellationToken));
        Assert.False(
            await verify.SharedAuditEvents.AnyAsync(
                item =>
                    item.ResourceId == employeeId &&
                    item.ActionCode == ProfilesAuditCodes.ProfileSelfUpdated &&
                    item.OccurredAt > before.UpdatedAt,
                TestContext.Current.CancellationToken));

        // Disposable database remains usable after trigger removal.
        var recovery = CreateUpdateService(verify);
        var recovered = await recovery.UpdateSelfAsync(
            employeeId,
            new ProfilePatchDocument
            {
                ProfessionalBiography = OptionalPatchString.FromString("Recovered"),
                WorkPhone = OptionalPatchString.Omitted,
                RowVersion = after.RowVersion,
            },
            TestContext.Current.CancellationToken);
        Assert.IsType<ProfileUpdateResult.Success>(recovered);
    }

    private static DatabaseProfileUpdateService CreateUpdateService(InternalSystemDbContext database) =>
        new(database, new SharedAuditEventWriter(database), new DatabaseProfileDirectoryService(database));

    private static async Task InstallAuditInsertFailureTriggerAsync(InternalSystemDbContext database)
    {
        await ExecuteAsync(
            database,
            """
            CREATE OR REPLACE FUNCTION internal.test_fail_shared_audit_insert()
            RETURNS trigger
            LANGUAGE plpgsql
            AS $$
            BEGIN
              RAISE EXCEPTION 'test_fail_shared_audit_insert';
            END;
            $$;

            DROP TRIGGER IF EXISTS trg_test_fail_shared_audit_insert ON internal.shared_audit_events;
            CREATE TRIGGER trg_test_fail_shared_audit_insert
            BEFORE INSERT ON internal.shared_audit_events
            FOR EACH ROW
            EXECUTE FUNCTION internal.test_fail_shared_audit_insert();
            """);
    }

    private static async Task RemoveAuditInsertFailureTriggerAsync(InternalSystemDbContext database)
    {
        await ExecuteAsync(
            database,
            """
            DROP TRIGGER IF EXISTS trg_test_fail_shared_audit_insert ON internal.shared_audit_events;
            DROP FUNCTION IF EXISTS internal.test_fail_shared_audit_insert();
            """);
    }

    private static async Task<Guid> SeedEmployeeWithProfileAsync(InternalSystemDbContext database, string displayName)
    {
        var employee = NewEmployee(displayName);
        database.Employees.Add(employee);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        await new DatabaseEmployeeProfileProvisioningService(database)
            .ProvisionEmptyProfileAsync(employee.Id, TestContext.Current.CancellationToken);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        return employee.Id;
    }

    private static Employee NewEmployee(string displayName) => new()
    {
        Id = Guid.NewGuid(),
        EmployeeNumber = Guid.NewGuid().ToString("N"),
        DisplayName = displayName,
        WorkEmail = $"{Guid.NewGuid():N}@example.test",
        EmploymentStatus = EmploymentStatus.Active,
        HiredAt = DateTimeOffset.UtcNow,
        ActivatedAt = DateTimeOffset.UtcNow,
        CreatedAt = DateTimeOffset.UtcNow,
        UpdatedAt = DateTimeOffset.UtcNow,
    };

    private static EmployeeJobAssignment NewJob(Guid employeeId, Guid actorId, string title, bool ended = false)
    {
        var started = DateTimeOffset.UtcNow.AddDays(ended ? -2 : 0);
        return new EmployeeJobAssignment
        {
            Id = Guid.NewGuid(),
            EmployeeId = employeeId,
            JobTitle = title,
            StartedAt = started,
            EndedAt = ended ? started.AddDays(1) : null,
            ChangeReason = "Test",
            AssignedByEmployeeId = actorId,
            CreatedAt = started,
        };
    }

    private static EmployeeDepartmentMembership NewDepartmentMembership(Guid employeeId, Guid actorId) => new()
    {
        Id = Guid.NewGuid(),
        EmployeeId = employeeId,
        DepartmentId = FoundationReferenceData.Departments.ItSolutionsId,
        StartedAt = DateTimeOffset.UtcNow,
        AssignedByEmployeeId = actorId,
        CreatedAt = DateTimeOffset.UtcNow,
    };

    private static EmployeeRoleAssignment NewRole(Guid employeeId, Guid actorId, Guid roleId, Guid? departmentId) => new()
    {
        Id = Guid.NewGuid(),
        EmployeeId = employeeId,
        RoleId = roleId,
        ScopeDepartmentId = departmentId,
        StartedAt = DateTimeOffset.UtcNow,
        AssignedByEmployeeId = actorId,
        CreatedAt = DateTimeOffset.UtcNow,
    };

    private static async Task ExecuteAsync(
        InternalSystemDbContext database,
        string sql,
        params NpgsqlParameter[] parameters)
    {
        var connection = (NpgsqlConnection)database.Database.GetDbConnection();
        if (connection.State != System.Data.ConnectionState.Open)
        {
            await connection.OpenAsync(TestContext.Current.CancellationToken);
        }

        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.Parameters.AddRange(parameters);
        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }

    private static async Task<bool> TableExistsAsync(InternalSystemDbContext database, string tableName)
    {
        var connection = (NpgsqlConnection)database.Database.GetDbConnection();
        if (connection.State != System.Data.ConnectionState.Open)
        {
            await connection.OpenAsync(TestContext.Current.CancellationToken);
        }

        await using var command = connection.CreateCommand();
        command.CommandText =
            "SELECT EXISTS (SELECT 1 FROM information_schema.tables WHERE table_schema = 'internal' AND table_name = @name)";
        command.Parameters.AddWithValue("name", tableName);
        return (bool)(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken))!;
    }

    private static async Task<HashSet<string>> ReadSchemaObjectNames(InternalSystemDbContext database)
    {
        var connection = (NpgsqlConnection)database.Database.GetDbConnection();
        if (connection.State != System.Data.ConnectionState.Open)
        {
            await connection.OpenAsync(TestContext.Current.CancellationToken);
        }

        await using var command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT indexname FROM pg_indexes WHERE schemaname = 'internal' AND tablename <> '__ef_migrations_history'
            UNION
            SELECT c.conname
            FROM pg_constraint c
            JOIN pg_namespace n ON n.oid = c.connamespace
            JOIN pg_class r ON r.oid = c.conrelid
            WHERE n.nspname = 'internal' AND r.relname <> '__ef_migrations_history'
            """;
        var result = new HashSet<string>(StringComparer.Ordinal);
        await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
        while (await reader.ReadAsync(TestContext.Current.CancellationToken))
        {
            result.Add(reader.GetString(0));
        }

        return result;
    }

    private static async Task<string> ReadSingleScalar(InternalSystemDbContext database, string sql)
    {
        var connection = (NpgsqlConnection)database.Database.GetDbConnection();
        if (connection.State != System.Data.ConnectionState.Open)
        {
            await connection.OpenAsync(TestContext.Current.CancellationToken);
        }

        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        var value = await command.ExecuteScalarAsync(TestContext.Current.CancellationToken);
        return value switch
        {
            string text => text,
            char character => character.ToString(),
            _ => value?.ToString() ?? string.Empty,
        };
    }
}
