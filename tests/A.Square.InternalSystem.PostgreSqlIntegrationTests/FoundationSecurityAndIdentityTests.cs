using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NpgsqlTypes;

namespace A.Square.InternalSystem.PostgreSqlIntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class FoundationSecurityAndIdentityTests(PostgreSqlFixture fixture) : IAsyncLifetime
{
    private PostgreSqlTestDatabase _testDatabase = null!;

    public async ValueTask InitializeAsync() =>
        _testDatabase = await fixture.CreateTestDatabaseAsync(TestContext.Current.CancellationToken);

    public ValueTask DisposeAsync() =>
        _testDatabase is null ? ValueTask.CompletedTask : _testDatabase.DisposeAsync();

    [Fact]
    public async Task Email_and_reference_codes_are_canonical_and_cannot_drift()
    {
        await using var database = _testDatabase.CreateDbContext();
        var employee = NewEmployee("  Mixed.Case@Example.Test  ");
        database.Employees.Add(employee);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        Assert.Equal("MIXED.CASE@EXAMPLE.TEST", employee.NormalizedWorkEmail);

        database.Employees.Add(NewEmployee("mixed.case@example.test"));
        await Assert.ThrowsAsync<DbUpdateException>(() => database.SaveChangesAsync(TestContext.Current.CancellationToken));
        database.ChangeTracker.Clear();

        database.Roles.Add(new Role
        {
            Id = Guid.NewGuid(),
            Code = " employee ",
            DisplayName = "Duplicate",
        });
        await Assert.ThrowsAsync<DbUpdateException>(() => database.SaveChangesAsync(TestContext.Current.CancellationToken));
        database.ChangeTracker.Clear();

        database.OrganizationalGroups.Add(new OrganizationalGroup
        {
            Id = Guid.NewGuid(),
            Code = " administration_committee ",
            DisplayName = "Duplicate",
            IsActive = true,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
        });
        await Assert.ThrowsAsync<DbUpdateException>(() => database.SaveChangesAsync(TestContext.Current.CancellationToken));
        database.ChangeTracker.Clear();

        database.Departments.Add(new Department
        {
            Id = Guid.NewGuid(),
            Code = " it_solutions ",
            DisplayName = "Duplicate",
            IsActive = true,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
        });
        await Assert.ThrowsAsync<DbUpdateException>(() => database.SaveChangesAsync(TestContext.Current.CancellationToken));
        database.ChangeTracker.Clear();

        await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(
            database,
            "UPDATE internal.employees SET normalized_work_email = 'forged@example.test' WHERE id = @id",
            new NpgsqlParameter<Guid>("id", employee.Id)));
        await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(
            database,
            "UPDATE internal.departments SET normalized_code = 'forged' WHERE id = @id",
            new NpgsqlParameter<Guid>("id", FoundationReferenceData.Departments.ItSolutionsId)));
        await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(
            database,
            "UPDATE internal.roles SET normalized_code = 'forged' WHERE id = @id",
            new NpgsqlParameter<Guid>("id", FoundationReferenceData.Roles.EmployeeId)));
        await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(
            database,
            "UPDATE internal.organizational_groups SET normalized_code = 'forged' WHERE id = @id",
            new NpgsqlParameter<Guid>("id", FoundationReferenceData.OrganizationalGroups.AdministrationCommitteeId)));
        await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(
            database,
            "UPDATE internal.employees SET work_email = ' ', normalized_work_email = '' WHERE id = @id",
            new NpgsqlParameter<Guid>("id", employee.Id)));
        await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(
            database,
            "UPDATE internal.departments SET code = ' ', normalized_code = '' WHERE id = @id",
            new NpgsqlParameter<Guid>("id", FoundationReferenceData.Departments.ItSolutionsId)));
        await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(
            database,
            "UPDATE internal.roles SET code = ' ', normalized_code = '' WHERE id = @id",
            new NpgsqlParameter<Guid>("id", FoundationReferenceData.Roles.EmployeeId)));
        await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(
            database,
            "UPDATE internal.organizational_groups SET code = ' ', normalized_code = '' WHERE id = @id",
            new NpgsqlParameter<Guid>("id", FoundationReferenceData.OrganizationalGroups.AdministrationCommitteeId)));

        var seedCodes = await database.Departments.Select(item => new { item.Code, item.NormalizedCode })
            .Concat(database.OrganizationalGroups.Select(item => new { item.Code, item.NormalizedCode }))
            .ToListAsync(TestContext.Current.CancellationToken);
        Assert.All(seedCodes, item => Assert.Equal(item.Code.Trim().ToUpperInvariant(), item.NormalizedCode));
        Assert.All(await database.Roles.ToListAsync(TestContext.Current.CancellationToken),
            role => Assert.Equal(role.Code.Trim().ToUpperInvariant(), role.NormalizedCode));
    }

    [Fact]
    public async Task Audit_records_require_actors_and_are_append_only()
    {
        await using var database = _testDatabase.CreateDbContext();
        var employee = NewEmployee();
        database.Employees.Add(employee);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);

        var operationId = Guid.NewGuid();
        var history = new EmployeeStatusHistory(
            Guid.NewGuid(), employee.Id, EmploymentStatus.PendingOnboarding, EmploymentStatus.Active,
            "Activated", employee.Id, DateTimeOffset.UtcNow, operationId);
        var changeSet = new EmploymentChangeSet(
            Guid.NewGuid(), employee.Id, "Activate", employee.Id, "Activated",
            new EmploymentAuditSnapshot(EmploymentStatus: "PendingOnboarding"),
            new EmploymentAuditSnapshot(EmploymentStatus: "Active"),
            Guid.NewGuid(), DateTimeOffset.UtcNow);
        database.AddRange(history, changeSet);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);

        database.Entry(history).Property(nameof(EmployeeStatusHistory.Reason)).CurrentValue = "rewrite";
        await Assert.ThrowsAsync<InvalidOperationException>(() => database.SaveChangesAsync(TestContext.Current.CancellationToken));
        database.ChangeTracker.Clear();

        changeSet = await database.EmploymentChangeSets.SingleAsync(
            item => item.TargetEmployeeId == employee.Id,
            TestContext.Current.CancellationToken);
        database.Entry(changeSet).Property(nameof(EmploymentChangeSet.Reason)).CurrentValue = "rewrite";
        await Assert.ThrowsAsync<InvalidOperationException>(() => database.SaveChangesAsync(TestContext.Current.CancellationToken));
        database.ChangeTracker.Clear();

        history = await database.EmployeeStatusHistory.SingleAsync(
            item => item.OperationId == operationId,
            TestContext.Current.CancellationToken);
        database.Remove(history);
        await Assert.ThrowsAsync<InvalidOperationException>(() => database.SaveChangesAsync(TestContext.Current.CancellationToken));
        database.ChangeTracker.Clear();

        changeSet = await database.EmploymentChangeSets.SingleAsync(
            item => item.TargetEmployeeId == employee.Id,
            TestContext.Current.CancellationToken);
        database.Remove(changeSet);
        await Assert.ThrowsAsync<InvalidOperationException>(() => database.SaveChangesAsync(TestContext.Current.CancellationToken));
        database.ChangeTracker.Clear();

        employee = await database.Employees.SingleAsync(
            item => item.Id == employee.Id,
            TestContext.Current.CancellationToken);
        database.Remove(employee);
        await Assert.ThrowsAsync<InvalidOperationException>(() => database.SaveChangesAsync(TestContext.Current.CancellationToken));
        database.ChangeTracker.Clear();

        await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(
            database,
            "UPDATE internal.employee_status_history SET reason = 'rewrite' WHERE operation_id = @operation_id",
            new NpgsqlParameter<Guid>("operation_id", operationId)));
        await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(
            database,
            "DELETE FROM internal.employee_status_history WHERE operation_id = @operation_id",
            new NpgsqlParameter<Guid>("operation_id", operationId)));
        await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(
            database,
            "UPDATE internal.employment_change_sets SET reason = 'rewrite' WHERE target_employee_id = @employee_id",
            new NpgsqlParameter<Guid>("employee_id", employee.Id)));
        await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(
            database,
            "DELETE FROM internal.employment_change_sets WHERE target_employee_id = @employee_id",
            new NpgsqlParameter<Guid>("employee_id", employee.Id)));

        await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(
            database,
            "INSERT INTO internal.employee_status_history (id, employee_id, previous_status, new_status, reason, changed_by_employee_id, changed_at, operation_id) VALUES (@id, @employee_id, 'Active', 'Deactivated', 'reason', NULL, now(), @operation_id)",
            new NpgsqlParameter<Guid>("id", Guid.NewGuid()),
            new NpgsqlParameter<Guid>("employee_id", employee.Id),
            new NpgsqlParameter<Guid>("operation_id", Guid.NewGuid())));
        await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(
            database,
            "INSERT INTO internal.employment_change_sets (id, target_employee_id, operation_type, performed_by_employee_id, before_snapshot, after_snapshot, correlation_id, performed_at) VALUES (@id, @employee_id, 'Hire', NULL, '{\"schema_version\":1}'::jsonb, '{\"schema_version\":1}'::jsonb, @correlation_id, now())",
            new NpgsqlParameter<Guid>("id", Guid.NewGuid()),
            new NpgsqlParameter<Guid>("employee_id", employee.Id),
            new NpgsqlParameter<Guid>("correlation_id", Guid.NewGuid())));
    }

    [Fact]
    public async Task Least_privilege_runtime_role_cannot_bypass_audit_triggers()
    {
        await using var database = _testDatabase.CreateDbContext();
        var employee = NewEmployee();
        database.Employees.Add(employee);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        database.EmployeeStatusHistory.Add(new(
            Guid.NewGuid(), employee.Id, EmploymentStatus.PendingOnboarding, EmploymentStatus.Active,
            "Activated", employee.Id, DateTimeOffset.UtcNow, Guid.NewGuid()));
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);

        var roleName = $"foundation_runtime_{Guid.NewGuid():N}";
        var quotedRole = $"\"{roleName}\"";
        var connection = (NpgsqlConnection)database.Database.GetDbConnection();
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await ExecuteOnConnectionAsync(connection, $"CREATE ROLE {quotedRole} NOLOGIN");
        try
        {
            await ExecuteOnConnectionAsync(connection, $"GRANT USAGE ON SCHEMA internal TO {quotedRole}");
            await ExecuteOnConnectionAsync(connection, $"GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA internal TO {quotedRole}");
            await ExecuteOnConnectionAsync(connection, $"SET ROLE {quotedRole}");

            await Assert.ThrowsAsync<PostgresException>(() => ExecuteOnConnectionAsync(
                connection,
                "UPDATE internal.employee_status_history SET reason = 'rewrite'"));
            await Assert.ThrowsAsync<PostgresException>(() => ExecuteOnConnectionAsync(
                connection,
                "DELETE FROM internal.employee_status_history"));
            var privilegeFailure = await Assert.ThrowsAsync<PostgresException>(() => ExecuteOnConnectionAsync(
                connection,
                "ALTER TABLE internal.employee_status_history DISABLE TRIGGER trg_employee_status_history_append_only"));
            Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, privilegeFailure.SqlState);
        }
        finally
        {
            await ExecuteOnConnectionAsync(connection, "RESET ROLE", CancellationToken.None);
            await ExecuteOnConnectionAsync(connection, $"DROP OWNED BY {quotedRole}", CancellationToken.None);
            await ExecuteOnConnectionAsync(connection, $"DROP ROLE {quotedRole}", CancellationToken.None);
        }
    }

    [Theory]
    [InlineData("unknown top-level key", "{\"schema_version\":1,\"unexpected\":true}")]
    [InlineData("unknown nested role key", "{\"schema_version\":1,\"role_codes\":[{\"role_code\":\"Employee\",\"unexpected\":true}]}")]
    [InlineData("alternate secret-like key", "{\"schema_version\":1,\"clientSecret\":\"secret\"}")]
    [InlineData("mixed casing", "{\"schema_version\":1,\"Work_Email\":\"person@example.test\"}")]
    [InlineData("nested object", "{\"schema_version\":1,\"display_name\":{\"value\":\"Test\"}}")]
    [InlineData("array object with unknown key", "{\"schema_version\":1,\"organizational_group_ids\":[{\"id\":\"30000000-0000-0000-0000-000000000001\",\"unexpected\":true}]}")]
    [InlineData("invalid scalar type", "{\"schema_version\":1,\"employee_number\":42}")]
    [InlineData("invalid UUID type", "{\"schema_version\":1,\"department_id\":\"not-a-uuid\"}")]
    [InlineData("invalid role-assignment shape", "{\"schema_version\":1,\"role_codes\":[{\"role_code\":\"Employee\",\"scope_department_id\":null}]}")]
    [InlineData("invalid schema version", "{\"schema_version\":2}")]
    public async Task Employment_snapshot_schema_rejects_each_invalid_payload_independently(
        string caseName,
        string invalidSnapshot)
    {
        Assert.False(string.IsNullOrWhiteSpace(caseName));
        await using var database = _testDatabase.CreateDbContext();
        var employee = NewEmployee();
        database.Employees.Add(employee);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<PostgresException>(() =>
            InsertRawChangeSetAsync(database, employee.Id, invalidSnapshot, "{\"schema_version\":1}"));
    }

    [Fact]
    public async Task Employment_snapshot_schema_accepts_allowlisted_and_nullable_values()
    {
        await using var database = _testDatabase.CreateDbContext();
        var employee = NewEmployee();
        database.Employees.Add(employee);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);

        const string validSnapshot = "{\"schema_version\":1,\"employee_number\":\"E-1\",\"display_name\":\"Test Employee\",\"work_email\":\"test@example.test\",\"employment_status\":\"Active\",\"hired_at\":\"2026-09-03T00:00:00Z\",\"activated_at\":\"2026-09-03T00:00:00Z\",\"deactivated_at\":null,\"job_title\":\"Engineer\",\"department_id\":\"10000000-0000-0000-0000-000000000001\",\"role_codes\":[\"Employee\",\"HeadOfDepartment\"],\"organizational_group_ids\":[\"30000000-0000-0000-0000-000000000001\"]}";
        const string nullableSnapshot = "{\"schema_version\":1,\"employee_number\":null,\"display_name\":null,\"work_email\":null,\"employment_status\":null,\"hired_at\":null,\"activated_at\":null,\"deactivated_at\":null,\"job_title\":null,\"department_id\":null,\"role_codes\":null,\"organizational_group_ids\":null}";

        await InsertRawChangeSetAsync(database, employee.Id, validSnapshot, nullableSnapshot, commit: true);
    }

    [Fact]
    public async Task Identity_contract_resolves_tenant_and_null_tenant_links_and_denies_inactive_or_unlinked_people()
    {
        await using var database = _testDatabase.CreateDbContext();
        var active = NewEmployee();
        var inactive = NewEmployee();
        var roleOnly = NewEmployee();
        inactive.EmploymentStatus = EmploymentStatus.Deactivated;
        inactive.DeactivatedAt = DateTimeOffset.UtcNow;
        database.Employees.AddRange(active, inactive, roleOnly);
        database.EmployeeRoleAssignments.Add(NewRole(active.Id, active.Id));
        database.EmployeeRoleAssignments.Add(NewRole(
            active.Id,
            active.Id,
            FoundationReferenceData.Roles.HeadOfDepartmentId,
            FoundationReferenceData.Departments.ItSolutionsId));
        database.EmployeeRoleAssignments.Add(NewRole(roleOnly.Id, active.Id));
        database.EmployeeDepartmentMemberships.Add(NewDepartmentMembership(active.Id, active.Id));
        database.OrganizationalGroupMemberships.Add(NewCommitteeMembership(active.Id, active.Id));
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);

        IEmployeeIdentityLinkRequestService identityRequests = new DatabaseEmployeeIdentityLinkRequestService(database);
        var tenantSubject = Guid.NewGuid().ToString("N");
        var noTenantSubject = Guid.NewGuid().ToString("N");
        var inactiveSubject = Guid.NewGuid().ToString("N");
        var roleOnlySubject = Guid.NewGuid().ToString("N");
        await identityRequests.RequestLinkAsync(new(active.Id, "cloudflare", "tenant", tenantSubject, DateTimeOffset.UtcNow, active.Id), TestContext.Current.CancellationToken);
        await identityRequests.RequestLinkAsync(new(active.Id, "cloudflare", null, noTenantSubject, DateTimeOffset.UtcNow, active.Id), TestContext.Current.CancellationToken);
        await identityRequests.RequestLinkAsync(new(inactive.Id, "cloudflare", "tenant", inactiveSubject, DateTimeOffset.UtcNow, active.Id), TestContext.Current.CancellationToken);
        await identityRequests.RequestLinkAsync(new(roleOnly.Id, "cloudflare", "tenant", roleOnlySubject, DateTimeOffset.UtcNow, active.Id), TestContext.Current.CancellationToken);

        ICurrentEmployeeContextResolver resolver = new DatabaseCurrentEmployeeContextResolver(database);
        var tenantContext = await resolver.ResolveAsync(new(true, "cloudflare", "tenant", tenantSubject), TestContext.Current.CancellationToken);
        var noTenantContext = await resolver.ResolveAsync(new(true, "cloudflare", null, noTenantSubject), TestContext.Current.CancellationToken);
        Assert.NotNull(tenantContext);
        Assert.NotNull(noTenantContext);
        Assert.Equal(FoundationReferenceData.Departments.ItSolutionsId, tenantContext.ActiveDepartmentId);
        Assert.Contains(tenantContext.Roles, role => role.RoleCode == "Administration");
        Assert.Contains(tenantContext.Roles, role =>
            role.RoleCode == "HeadOfDepartment" &&
            role.ScopeDepartmentId == FoundationReferenceData.Departments.ItSolutionsId);
        Assert.Contains(tenantContext.OrganizationalGroups, group => group.GroupId == FoundationReferenceData.OrganizationalGroups.AdministrationCommitteeId);
        Assert.Equal(tenantContext.EmployeeId, noTenantContext.EmployeeId);
        Assert.Equal(tenantContext.ActiveDepartmentId, noTenantContext.ActiveDepartmentId);
        Assert.Equal(tenantContext.Roles.Select(role => (role.RoleCode, role.ScopeDepartmentId)), noTenantContext.Roles.Select(role => (role.RoleCode, role.ScopeDepartmentId)));
        Assert.Equal(tenantContext.OrganizationalGroups.Select(group => (group.GroupId, group.GroupCode)), noTenantContext.OrganizationalGroups.Select(group => (group.GroupId, group.GroupCode)));

        var roleOnlyContext = await resolver.ResolveAsync(new(true, "cloudflare", "tenant", roleOnlySubject), TestContext.Current.CancellationToken);
        Assert.NotNull(roleOnlyContext);
        Assert.Contains(roleOnlyContext.Roles, role => role.RoleCode == "Administration");
        Assert.Empty(roleOnlyContext.OrganizationalGroups);
        Assert.Null(roleOnlyContext.ActiveDepartmentId);

        Assert.Null(await resolver.ResolveAsync(new(true, "cloudflare", null, tenantSubject), TestContext.Current.CancellationToken));
        Assert.Null(await resolver.ResolveAsync(new(true, "cloudflare", "tenant", inactiveSubject), TestContext.Current.CancellationToken));
        Assert.Null(await resolver.ResolveAsync(new(true, "cloudflare", "tenant", "missing-subject"), TestContext.Current.CancellationToken));

        Assert.True(await identityRequests.RequestUnlinkAsync(new("cloudflare", "tenant", tenantSubject, DateTimeOffset.UtcNow.AddMinutes(1)), TestContext.Current.CancellationToken));
        Assert.Null(await resolver.ResolveAsync(new(true, "cloudflare", "tenant", tenantSubject), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Null_tenant_identity_uniqueness_operation_ids_and_correlation_ids_are_database_enforced()
    {
        await using var database = _testDatabase.CreateDbContext();
        var employee = NewEmployee();
        database.Employees.Add(employee);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);

        var subject = Guid.NewGuid().ToString("N");
        database.EmployeeIdentityLinks.AddRange(
            NewIdentityLink(employee.Id, subject),
            NewIdentityLink(employee.Id, subject));
        await Assert.ThrowsAsync<DbUpdateException>(() => database.SaveChangesAsync(TestContext.Current.CancellationToken));
        database.ChangeTracker.Clear();

        var operationId = Guid.NewGuid();
        database.EmployeeStatusHistory.Add(new(
            Guid.NewGuid(), employee.Id, EmploymentStatus.PendingOnboarding, EmploymentStatus.Active,
            null, employee.Id, DateTimeOffset.UtcNow, operationId));
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        database.EmployeeStatusHistory.Add(new(
            Guid.NewGuid(), employee.Id, EmploymentStatus.Active, EmploymentStatus.Active,
            null, employee.Id, DateTimeOffset.UtcNow, operationId));
        await Assert.ThrowsAsync<DbUpdateException>(() => database.SaveChangesAsync(TestContext.Current.CancellationToken));
        database.ChangeTracker.Clear();

        var correlationId = Guid.NewGuid();
        database.EmploymentChangeSets.AddRange(
            NewChangeSet(employee.Id, correlationId),
            NewChangeSet(employee.Id, correlationId));
        await Assert.ThrowsAsync<DbUpdateException>(() => database.SaveChangesAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Effective_period_and_role_scope_updates_are_database_enforced()
    {
        await using var database = _testDatabase.CreateDbContext();
        var employee = NewEmployee();
        database.Employees.Add(employee);
        database.EmployeeDepartmentMemberships.Add(NewDepartmentMembership(employee.Id, employee.Id));
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);

        var head = new EmployeeRoleAssignment
        {
            Id = Guid.NewGuid(),
            EmployeeId = employee.Id,
            RoleId = FoundationReferenceData.Roles.HeadOfDepartmentId,
            ScopeDepartmentId = FoundationReferenceData.Departments.ItSolutionsId,
            StartedAt = DateTimeOffset.UtcNow,
            AssignedByEmployeeId = employee.Id,
            CreatedAt = DateTimeOffset.UtcNow,
        };
        database.EmployeeRoleAssignments.Add(head);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        head.ScopeDepartmentId = FoundationReferenceData.Departments.EventsId;
        await Assert.ThrowsAsync<DbUpdateException>(() => database.SaveChangesAsync(TestContext.Current.CancellationToken));
        database.ChangeTracker.Clear();

        var startedAt = DateTimeOffset.UtcNow;
        database.EmployeeJobAssignments.Add(new()
        {
            Id = Guid.NewGuid(),
            EmployeeId = employee.Id,
            JobTitle = "Invalid history",
            StartedAt = startedAt,
            EndedAt = startedAt.AddMilliseconds(-1),
            ChangeReason = "Test",
            AssignedByEmployeeId = employee.Id,
            CreatedAt = startedAt,
        });
        await Assert.ThrowsAsync<DbUpdateException>(() => database.SaveChangesAsync(TestContext.Current.CancellationToken));
        database.ChangeTracker.Clear();

        database.EmployeeJobAssignments.Add(new()
        {
            Id = Guid.NewGuid(),
            EmployeeId = employee.Id,
            JobTitle = "Equal-boundary history",
            StartedAt = startedAt,
            EndedAt = startedAt,
            ChangeReason = "Test",
            AssignedByEmployeeId = employee.Id,
            CreatedAt = startedAt,
        });
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Concurrent_membership_end_and_head_assignment_cannot_commit_an_invalid_pair()
    {
        Guid employeeId;
        await using (var setup = _testDatabase.CreateDbContext())
        {
            var employee = NewEmployee();
            employeeId = employee.Id;
            setup.Employees.Add(employee);
            setup.EmployeeDepartmentMemberships.Add(NewDepartmentMembership(employee.Id, employee.Id));
            await setup.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var membershipDatabase = _testDatabase.CreateDbContext();
        await using var roleDatabase = _testDatabase.CreateDbContext();
        await using var membershipTransaction = await membershipDatabase.Database.BeginTransactionAsync(TestContext.Current.CancellationToken);
        var membership = await membershipDatabase.EmployeeDepartmentMemberships.SingleAsync(
            item => item.EmployeeId == employeeId && item.EndedAt == null,
            TestContext.Current.CancellationToken);
        membership.EndedAt = DateTimeOffset.UtcNow;
        await membershipDatabase.SaveChangesAsync(TestContext.Current.CancellationToken);

        roleDatabase.EmployeeRoleAssignments.Add(new()
        {
            Id = Guid.NewGuid(),
            EmployeeId = employeeId,
            RoleId = FoundationReferenceData.Roles.HeadOfDepartmentId,
            ScopeDepartmentId = FoundationReferenceData.Departments.ItSolutionsId,
            StartedAt = DateTimeOffset.UtcNow,
            AssignedByEmployeeId = employeeId,
            CreatedAt = DateTimeOffset.UtcNow,
        });
        var roleWrite = roleDatabase.SaveChangesAsync(TestContext.Current.CancellationToken);
        await Task.Delay(200, TestContext.Current.CancellationToken);
        Assert.False(roleWrite.IsCompleted);
        await membershipTransaction.CommitAsync(TestContext.Current.CancellationToken);
        await Assert.ThrowsAsync<DbUpdateException>(() => roleWrite);
    }

    [Fact]
    public async Task Concurrent_head_assignment_and_membership_end_cannot_commit_an_invalid_pair_in_reverse_order()
    {
        Guid employeeId;
        await using (var setup = _testDatabase.CreateDbContext())
        {
            var employee = NewEmployee();
            employeeId = employee.Id;
            setup.Employees.Add(employee);
            setup.EmployeeDepartmentMemberships.Add(NewDepartmentMembership(employee.Id, employee.Id));
            await setup.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var roleDatabase = _testDatabase.CreateDbContext();
        await using var membershipDatabase = _testDatabase.CreateDbContext();
        await using var roleTransaction = await roleDatabase.Database.BeginTransactionAsync(TestContext.Current.CancellationToken);
        roleDatabase.EmployeeRoleAssignments.Add(new()
        {
            Id = Guid.NewGuid(),
            EmployeeId = employeeId,
            RoleId = FoundationReferenceData.Roles.HeadOfDepartmentId,
            ScopeDepartmentId = FoundationReferenceData.Departments.ItSolutionsId,
            StartedAt = DateTimeOffset.UtcNow,
            AssignedByEmployeeId = employeeId,
            CreatedAt = DateTimeOffset.UtcNow,
        });
        await roleDatabase.SaveChangesAsync(TestContext.Current.CancellationToken);

        var membership = await membershipDatabase.EmployeeDepartmentMemberships.SingleAsync(
            item => item.EmployeeId == employeeId && item.EndedAt == null,
            TestContext.Current.CancellationToken);
        membership.EndedAt = DateTimeOffset.UtcNow;
        var membershipWrite = membershipDatabase.SaveChangesAsync(TestContext.Current.CancellationToken);
        await Task.Delay(200, TestContext.Current.CancellationToken);
        Assert.False(membershipWrite.IsCompleted);
        await roleTransaction.CommitAsync(TestContext.Current.CancellationToken);
        await Assert.ThrowsAsync<DbUpdateException>(() => membershipWrite);
    }

    [Fact]
    public async Task Concurrent_role_and_membership_updates_serialize_before_row_locks_without_deadlock_or_timeout()
    {
        Guid employeeId;
        await using (var setup = _testDatabase.CreateDbContext())
        {
            var employee = NewEmployee();
            employeeId = employee.Id;
            setup.Employees.Add(employee);
            setup.EmployeeDepartmentMemberships.Add(NewDepartmentMembership(employee.Id, employee.Id));
            await setup.SaveChangesAsync(TestContext.Current.CancellationToken);
            setup.EmployeeRoleAssignments.Add(NewRole(
                employee.Id,
                employee.Id,
                FoundationReferenceData.Roles.HeadOfDepartmentId,
                FoundationReferenceData.Departments.ItSolutionsId));
            await setup.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var roleDatabase = _testDatabase.CreateDbContext();
        await using var membershipDatabase = _testDatabase.CreateDbContext();
        await using var roleTransaction = await roleDatabase.Database.BeginTransactionAsync(TestContext.Current.CancellationToken);
        await using var membershipTransaction = await membershipDatabase.Database.BeginTransactionAsync(TestContext.Current.CancellationToken);

        var role = await roleDatabase.EmployeeRoleAssignments.SingleAsync(
            item => item.EmployeeId == employeeId && item.EndedAt == null,
            TestContext.Current.CancellationToken);
        var membership = await membershipDatabase.EmployeeDepartmentMemberships.SingleAsync(
            item => item.EmployeeId == employeeId && item.EndedAt == null,
            TestContext.Current.CancellationToken);
        role.Reason = "Concurrent role update";
        membership.ChangeReason = "Concurrent membership update";

        var roleWrite = roleDatabase.SaveChangesAsync(TestContext.Current.CancellationToken);
        var membershipWrite = membershipDatabase.SaveChangesAsync(TestContext.Current.CancellationToken);
        var firstWrite = await Task.WhenAny(roleWrite, membershipWrite)
            .WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        await firstWrite;

        var secondWrite = ReferenceEquals(firstWrite, roleWrite) ? membershipWrite : roleWrite;
        Assert.False(secondWrite.IsCompleted);

        if (ReferenceEquals(firstWrite, roleWrite))
        {
            await roleTransaction.CommitAsync(TestContext.Current.CancellationToken);
            await membershipWrite.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            await membershipTransaction.CommitAsync(TestContext.Current.CancellationToken);
        }
        else
        {
            await membershipTransaction.CommitAsync(TestContext.Current.CancellationToken);
            await roleWrite.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            await roleTransaction.CommitAsync(TestContext.Current.CancellationToken);
        }

        await using var verification = _testDatabase.CreateDbContext();
        Assert.Equal(
            "Concurrent role update",
            await verification.EmployeeRoleAssignments
                .Where(item => item.EmployeeId == employeeId && item.EndedAt == null)
                .Select(item => item.Reason)
                .SingleAsync(TestContext.Current.CancellationToken));
        Assert.Equal(
            "Concurrent membership update",
            await verification.EmployeeDepartmentMemberships
                .Where(item => item.EmployeeId == employeeId && item.EndedAt == null)
                .Select(item => item.ChangeReason)
                .SingleAsync(TestContext.Current.CancellationToken));
    }

    private static async Task InsertRawChangeSetAsync(
        InternalSystemDbContext database,
        Guid employeeId,
        string beforeSnapshot,
        string afterSnapshot,
        bool commit = false)
    {
        await using var connection = new NpgsqlConnection(database.Database.GetConnectionString());
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand(
            "INSERT INTO internal.employment_change_sets (id, target_employee_id, operation_type, performed_by_employee_id, reason, before_snapshot, after_snapshot, correlation_id, performed_at) VALUES (@id, @employee_id, 'Hire', @employee_id, NULL, @before_snapshot, @after_snapshot, @correlation_id, now())",
            connection,
            transaction);
        command.Parameters.Add(new NpgsqlParameter<Guid>("id", Guid.NewGuid()));
        command.Parameters.Add(new NpgsqlParameter<Guid>("employee_id", employeeId));
        command.Parameters.Add(new NpgsqlParameter("before_snapshot", NpgsqlDbType.Jsonb) { Value = beforeSnapshot });
        command.Parameters.Add(new NpgsqlParameter("after_snapshot", NpgsqlDbType.Jsonb) { Value = afterSnapshot });
        command.Parameters.Add(new NpgsqlParameter<Guid>("correlation_id", Guid.NewGuid()));
        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);

        if (commit)
        {
            await transaction.CommitAsync(TestContext.Current.CancellationToken);
        }
    }

    private static async Task<int> ExecuteAsync(
        InternalSystemDbContext database,
        string commandText,
        params NpgsqlParameter[] parameters)
    {
        var connection = (NpgsqlConnection)database.Database.GetDbConnection();
        if (connection.State != System.Data.ConnectionState.Open)
        {
            await connection.OpenAsync(TestContext.Current.CancellationToken);
        }

        await using var command = new NpgsqlCommand(commandText, connection);
        command.Parameters.AddRange(parameters);
        return await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }

    private static async Task<int> ExecuteOnConnectionAsync(
        NpgsqlConnection connection,
        string commandText,
        CancellationToken? cancellationToken = null)
    {
        await using var command = new NpgsqlCommand(commandText, connection);
        return await command.ExecuteNonQueryAsync(cancellationToken ?? TestContext.Current.CancellationToken);
    }

    private static Employee NewEmployee(string? workEmail = null) => new()
    {
        Id = Guid.NewGuid(),
        EmployeeNumber = Guid.NewGuid().ToString("N"),
        DisplayName = "Security Test Employee",
        WorkEmail = workEmail ?? $"{Guid.NewGuid():N}@example.test",
        EmploymentStatus = EmploymentStatus.Active,
        HiredAt = DateTimeOffset.UtcNow,
        ActivatedAt = DateTimeOffset.UtcNow,
        CreatedAt = DateTimeOffset.UtcNow,
        UpdatedAt = DateTimeOffset.UtcNow,
    };

    private static EmployeeRoleAssignment NewRole(
        Guid employeeId,
        Guid actorId,
        Guid? roleId = null,
        Guid? scopeDepartmentId = null) => new()
        {
            Id = Guid.NewGuid(),
            EmployeeId = employeeId,
            RoleId = roleId ?? FoundationReferenceData.Roles.AdministrationId,
            ScopeDepartmentId = scopeDepartmentId,
            StartedAt = DateTimeOffset.UtcNow,
            AssignedByEmployeeId = actorId,
            CreatedAt = DateTimeOffset.UtcNow,
        };

    private static OrganizationalGroupMembership NewCommitteeMembership(Guid employeeId, Guid actorId) => new()
    {
        Id = Guid.NewGuid(),
        OrganizationalGroupId = FoundationReferenceData.OrganizationalGroups.AdministrationCommitteeId,
        EmployeeId = employeeId,
        StartedAt = DateTimeOffset.UtcNow,
        AssignedByEmployeeId = actorId,
        CreatedAt = DateTimeOffset.UtcNow,
    };

    private static EmployeeDepartmentMembership NewDepartmentMembership(Guid employeeId, Guid actorId) => new()
    {
        Id = Guid.NewGuid(),
        EmployeeId = employeeId,
        DepartmentId = FoundationReferenceData.Departments.ItSolutionsId,
        StartedAt = DateTimeOffset.UtcNow,
        AssignedByEmployeeId = actorId,
        CreatedAt = DateTimeOffset.UtcNow,
    };

    private static EmployeeIdentityLink NewIdentityLink(Guid employeeId, string subject) => new()
    {
        Id = Guid.NewGuid(),
        EmployeeId = employeeId,
        IdentityProvider = "cloudflare",
        SubjectId = subject,
        LinkedAt = DateTimeOffset.UtcNow,
    };

    private static EmploymentChangeSet NewChangeSet(Guid employeeId, Guid correlationId) => new(
        Guid.NewGuid(), employeeId, "Hire", employeeId, null,
        new EmploymentAuditSnapshot(), new EmploymentAuditSnapshot(), correlationId, DateTimeOffset.UtcNow);
}
