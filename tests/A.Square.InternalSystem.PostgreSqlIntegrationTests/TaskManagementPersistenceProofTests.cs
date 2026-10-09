using System.Collections.Immutable;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence;
using A.Square.InternalSystem.TaskManagement.Application;
using A.Square.InternalSystem.TaskManagement.Domain;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace A.Square.InternalSystem.PostgreSqlIntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class TaskManagementPersistenceProofTests(PostgreSqlFixture fixture) : IAsyncLifetime
{
    private const string TaskMigrationId = "20260924232823_AddTaskManagement";
    private const string FilesMigrationId = "20260924232840_AddFilesRepository";
    private const string SixMigrationId = "20260924232818_AddMeetingDetails";
    private PostgreSqlTestDatabase _testDatabase = null!;

    public async ValueTask InitializeAsync() =>
        _testDatabase = await fixture.CreateTestDatabaseAsync(TestContext.Current.CancellationToken);

    public ValueTask DisposeAsync() =>
        _testDatabase is null ? ValueTask.CompletedTask : _testDatabase.DisposeAsync();

    [Fact]
    public async Task Migration_creates_task_tables_constraints_and_indexes()
    {
        await using var database = _testDatabase.CreateDbContext();
        var migrations = await database.Database.GetAppliedMigrationsAsync(TestContext.Current.CancellationToken);
        MigrationHistoryAssert.AppliedThrough(database, migrations);

        Assert.Equal(
            ["task_assignment_status_history", "task_assignments", "tasks"],
            await ReadTextColumnAsync(
                database,
                """
                SELECT table_name
                FROM information_schema.tables
                WHERE table_schema = 'internal' AND table_name LIKE 'task%'
                ORDER BY table_name
                """));

        Assert.Contains(
            "ux_task_assignments_unresolved_assignee",
            await ReadTextColumnAsync(
                database,
                """
                SELECT indexname
                FROM pg_indexes
                WHERE schemaname = 'internal' AND tablename LIKE 'task%'
                ORDER BY indexname
                """));
        Assert.Contains(
            "fk_task_assignments_department_snapshot",
            await ReadTextColumnAsync(
                database,
                """
                SELECT c.conname
                FROM pg_constraint c
                JOIN pg_namespace n ON n.oid = c.connamespace
                JOIN pg_class r ON r.oid = c.conrelid
                WHERE n.nspname = 'internal' AND r.relname LIKE 'task%'
                ORDER BY c.conname
                """));
    }

    [Fact]
    public async Task Upgrade_from_six_migrations_applies_task_management()
    {
        await using var upgradeDatabase = await fixture.CreateTestDatabaseAsync(
            SixMigrationId,
            TestContext.Current.CancellationToken);
        await using (var before = upgradeDatabase.CreateDbContext())
        {
            MigrationHistoryAssert.AppliedThrough(
                before,
                await before.Database.GetAppliedMigrationsAsync(TestContext.Current.CancellationToken),
                SixMigrationId);
            Assert.False(await TableExistsAsync(before, "tasks"));
        }

        await upgradeDatabase.MigrateToAsync(null, TestContext.Current.CancellationToken);
        await using var after = upgradeDatabase.CreateDbContext();
        MigrationHistoryAssert.AppliedThrough(
            after,
            await after.Database.GetAppliedMigrationsAsync(TestContext.Current.CancellationToken));
        Assert.True(await TableExistsAsync(after, "tasks"));
        Assert.True(await TableExistsAsync(after, "task_assignments"));
        Assert.True(await TableExistsAsync(after, "task_assignment_status_history"));
    }

    [Fact]
    public async Task Partial_uniqueness_and_operation_id_are_enforced()
    {
        await using var database = _testDatabase.CreateDbContext();
        var creator = await SeedEmployeeAsync(database, "Task Constraint Creator");
        var assignee = await SeedEmployeeAsync(database, "Task Constraint Assignee");
        var now = DateTimeOffset.UtcNow;
        var task = new TaskItem(
            Guid.NewGuid(),
            "Constraint Task",
            null,
            TaskPriorities.Normal,
            now.AddDays(1),
            "Etc/UTC",
            creator.Id,
            now,
            Guid.NewGuid());
        var first = new TaskAssignment(
            Guid.NewGuid(),
            task.Id,
            assignee.Id,
            null,
            creator.Id,
            now,
            Guid.NewGuid());
        database.TaskItems.Add(task);
        database.TaskAssignments.Add(first);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);

        database.TaskAssignments.Add(new TaskAssignment(
            Guid.NewGuid(),
            task.Id,
            assignee.Id,
            null,
            creator.Id,
            now,
            Guid.NewGuid()));
        var duplicate = await Assert.ThrowsAsync<DbUpdateException>(
            () => database.SaveChangesAsync(TestContext.Current.CancellationToken));
        Assert.Equal("ux_task_assignments_unresolved_assignee", FindPostgresException(duplicate)?.ConstraintName);
        database.ChangeTracker.Clear();

        var trackedAssignment = await database.TaskAssignments.SingleAsync(
            item => item.Id == first.Id,
            TestContext.Current.CancellationToken);
        var operationId = Guid.NewGuid();
        var history = new TaskAssignmentStatusHistory(
            Guid.NewGuid(),
            trackedAssignment.Id,
            TaskAssignmentStatuses.PendingAcceptance,
            TaskAssignmentStatuses.Accepted,
            assignee.Id,
            null,
            operationId,
            trackedAssignment.RowVersion,
            Guid.NewGuid(),
            now);
        trackedAssignment.Accept(now);
        database.TaskAssignmentStatusHistories.Add(history);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        database.ChangeTracker.Clear();

        database.TaskAssignmentStatusHistories.Add(new TaskAssignmentStatusHistory(
            Guid.NewGuid(),
            first.Id,
            TaskAssignmentStatuses.Accepted,
            TaskAssignmentStatuses.InProgress,
            assignee.Id,
            null,
            operationId,
            Guid.NewGuid(),
            Guid.NewGuid(),
            now));
        var opConflict = await Assert.ThrowsAsync<DbUpdateException>(
            () => database.SaveChangesAsync(TestContext.Current.CancellationToken));
        Assert.Equal(
            "ux_task_assignment_status_history_operation",
            FindPostgresException(opConflict)?.ConstraintName);
    }

    [Fact]
    public async Task Command_service_maps_operation_id_unique_race()
    {
        Guid assigneeId;
        Guid taskId;
        Guid assignmentId;
        Guid rowVersion;
        await using (var setup = _testDatabase.CreateDbContext())
        {
            var creator = await SeedEmployeeAsync(setup, "Race Op Creator");
            var assignee = await SeedEmployeeAsync(setup, "Race Op Assignee");
            assigneeId = assignee.Id;
            var now = DateTimeOffset.UtcNow;
            var task = new TaskItem(
                Guid.NewGuid(),
                "Race Op Task",
                null,
                TaskPriorities.Normal,
                now.AddDays(1),
                "Etc/UTC",
                creator.Id,
                now,
                Guid.NewGuid());
            var assignment = new TaskAssignment(
                Guid.NewGuid(),
                task.Id,
                assignee.Id,
                null,
                creator.Id,
                now,
                Guid.NewGuid());
            task.Assignments.Add(assignment);
            setup.TaskItems.Add(task);
            setup.TaskAssignments.Add(assignment);
            await setup.SaveChangesAsync(TestContext.Current.CancellationToken);
            taskId = task.Id;
            assignmentId = assignment.Id;
            rowVersion = assignment.RowVersion;
        }

        var operationId = Guid.NewGuid();
        var caller = ActiveCaller(assigneeId);
        await using var firstDb = _testDatabase.CreateDbContext();
        await using var secondDb = _testDatabase.CreateDbContext();
        var first = new DatabaseTaskManagementCommandService(
            firstDb,
            new SharedAuditEventWriter(firstDb),
            TimeProvider.System);
        var second = new DatabaseTaskManagementCommandService(
            secondDb,
            new SharedAuditEventWriter(secondDb),
            TimeProvider.System);

        var results = await Task.WhenAll(
            first.AcceptAsync(
                caller,
                taskId,
                assignmentId,
                rowVersion,
                operationId,
                Guid.NewGuid(),
                TestContext.Current.CancellationToken),
            second.AcceptAsync(
                caller,
                taskId,
                assignmentId,
                rowVersion,
                operationId,
                Guid.NewGuid(),
                TestContext.Current.CancellationToken));

        Assert.Contains(
            results,
            result => result is TaskMutationResult.Success or TaskMutationResult.NoOp);
        Assert.DoesNotContain(
            results,
            result => result is not TaskMutationResult.Success
                and not TaskMutationResult.NoOp
                and not TaskMutationResult.ConcurrencyConflict);

        await using var verify = _testDatabase.CreateDbContext();
        Assert.Equal(
            1,
            await verify.TaskAssignmentStatusHistories.CountAsync(
                item => item.TaskAssignmentId == assignmentId && item.OperationId == operationId,
                TestContext.Current.CancellationToken));
        Assert.Equal(
            TaskAssignmentStatuses.Accepted,
            (await verify.TaskAssignments.SingleAsync(
                item => item.Id == assignmentId,
                TestContext.Current.CancellationToken)).Status);
    }

    [Fact]
    public async Task Replace_final_unresolved_assignment_inserts_via_explicit_add()
    {
        await using var database = _testDatabase.CreateDbContext();
        var creator = await SeedEmployeeAsync(database, "Replace Explicit Creator");
        var firstAssignee = await SeedEmployeeAsync(database, "Replace Explicit First");
        var secondAssignee = await SeedEmployeeAsync(database, "Replace Explicit Second");
        var now = DateTimeOffset.UtcNow;
        var task = new TaskItem(
            Guid.NewGuid(),
            "Replace Explicit Task",
            null,
            TaskPriorities.Normal,
            now.AddDays(1),
            "Etc/UTC",
            creator.Id,
            now,
            Guid.NewGuid());
        var assignment = new TaskAssignment(
            Guid.NewGuid(),
            task.Id,
            firstAssignee.Id,
            null,
            creator.Id,
            now,
            Guid.NewGuid());
        task.Assignments.Add(assignment);
        database.TaskItems.Add(task);
        database.TaskAssignments.Add(assignment);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        database.ChangeTracker.Clear();

        var commands = new DatabaseTaskManagementCommandService(
            database,
            new SharedAuditEventWriter(database),
            TimeProvider.System);
        var result = await commands.ReplaceAsync(
            ActiveCaller(creator.Id, roleCode: "CEO"),
            task.Id,
            assignment.Id,
            assignment.RowVersion,
            secondAssignee.Id,
            Guid.NewGuid(),
            Guid.NewGuid(),
            TestContext.Current.CancellationToken);
        var success = Assert.IsType<TaskMutationResult.Success>(result);
        Assert.Equal(2, success.Task.Assignments.Count);
        var replaced = success.Task.Assignments.Single(item => item.Id == assignment.Id);
        Assert.Equal(TaskAssignmentStatuses.Replaced, replaced.Status);
        Assert.NotNull(replaced.ReplacementAssignmentId);
        var replacement = success.Task.Assignments.Single(item => item.Id == replaced.ReplacementAssignmentId);
        Assert.Equal(secondAssignee.Id, replacement.AssigneeEmployeeId);
        Assert.Equal(TaskAssignmentStatuses.PendingAcceptance, replacement.Status);

        database.ChangeTracker.Clear();
        Assert.Equal(
            2,
            await database.TaskAssignments.CountAsync(
                item => item.TaskId == task.Id,
                TestContext.Current.CancellationToken));
        Assert.Equal(
            1,
            await database.TaskAssignmentStatusHistories.CountAsync(
                item =>
                    item.TaskAssignmentId == assignment.Id &&
                    item.NewStatus == TaskAssignmentStatuses.Replaced,
                TestContext.Current.CancellationToken));
        Assert.Equal(
            1,
            await database.SharedAuditEvents.CountAsync(
                item =>
                    item.ResourceId == assignment.Id &&
                    item.ActionCode == TaskManagementAuditCodes.TaskAssignmentReplaced,
                TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Inactive_caller_list_returns_empty_via_query_service()
    {
        await using var database = _testDatabase.CreateDbContext();
        var creator = await SeedEmployeeAsync(database, "Inactive List Creator");
        var assignee = await SeedEmployeeAsync(database, "Inactive List Assignee");
        var now = DateTimeOffset.UtcNow;
        var task = new TaskItem(
            Guid.NewGuid(),
            "Inactive List Task",
            null,
            TaskPriorities.Normal,
            now.AddDays(1),
            "Etc/UTC",
            creator.Id,
            now,
            Guid.NewGuid());
        var assignment = new TaskAssignment(
            Guid.NewGuid(),
            task.Id,
            assignee.Id,
            null,
            creator.Id,
            now,
            Guid.NewGuid());
        database.TaskItems.Add(task);
        database.TaskAssignments.Add(assignment);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);

        var queries = new DatabaseTaskManagementQueryService(database, TimeProvider.System);
        var inactiveCeo = new CurrentEmployeeAuthorizationContext(
            creator.Id,
            "Deactivated",
            null,
            [new ActiveRoleGrant("CEO", null)],
            ImmutableArray<ActiveOrganizationalGroup>.Empty);
        var result = await queries.ListAsync(
            inactiveCeo,
            new TaskListQuery(1, 50, false, null, null, null, null, null, null, null),
            TestContext.Current.CancellationToken);
        Assert.Empty(result.Items);
        Assert.Equal(0, result.TotalCount);
    }

    [Fact]
    public async Task Hard_delete_and_history_mutation_are_prohibited()
    {
        await using var database = _testDatabase.CreateDbContext();
        var creator = await SeedEmployeeAsync(database, "Task Append Creator");
        var assignee = await SeedEmployeeAsync(database, "Task Append Assignee");
        var now = DateTimeOffset.UtcNow;
        var task = new TaskItem(
            Guid.NewGuid(),
            "Append Task",
            null,
            TaskPriorities.Low,
            now.AddDays(2),
            "Etc/UTC",
            creator.Id,
            now,
            Guid.NewGuid());
        var assignment = new TaskAssignment(
            Guid.NewGuid(),
            task.Id,
            assignee.Id,
            null,
            creator.Id,
            now,
            Guid.NewGuid());
        database.TaskItems.Add(task);
        database.TaskAssignments.Add(assignment);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);

        var history = new TaskAssignmentStatusHistory(
            Guid.NewGuid(),
            assignment.Id,
            TaskAssignmentStatuses.PendingAcceptance,
            TaskAssignmentStatuses.Accepted,
            assignee.Id,
            null,
            Guid.NewGuid(),
            assignment.RowVersion,
            Guid.NewGuid(),
            now);
        database.TaskAssignmentStatusHistories.Add(history);
        assignment.Accept(now);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        database.ChangeTracker.Clear();

        var tracked = await database.TaskAssignmentStatusHistories.SingleAsync(
            item => item.Id == history.Id,
            TestContext.Current.CancellationToken);
        tracked.VersionAfter = Guid.NewGuid();
        var mutated = await Assert.ThrowsAsync<InvalidOperationException>(
            () => database.SaveChangesAsync(TestContext.Current.CancellationToken));
        Assert.Contains("append-only", mutated.Message, StringComparison.OrdinalIgnoreCase);

        database.ChangeTracker.Clear();
        database.Remove(await database.TaskItems.SingleAsync(item => item.Id == task.Id, TestContext.Current.CancellationToken));
        var deleted = await Assert.ThrowsAsync<InvalidOperationException>(
            () => database.SaveChangesAsync(TestContext.Current.CancellationToken));
        Assert.Contains("Hard deletion", deleted.Message, StringComparison.OrdinalIgnoreCase);
    }
    private static CurrentEmployeeAuthorizationContext ActiveCaller(
        Guid employeeId,
        string roleCode = "Employee",
        Guid? scopeDepartmentId = null) =>
        new(
            employeeId,
            "Active",
            scopeDepartmentId,
            roleCode == "Employee"
                ? ImmutableArray<ActiveRoleGrant>.Empty
                : [new ActiveRoleGrant(roleCode, scopeDepartmentId)],
            ImmutableArray<ActiveOrganizationalGroup>.Empty);

    private static async Task<Employee> SeedEmployeeAsync(InternalSystemDbContext database, string name)
    {
        var now = DateTimeOffset.UtcNow;
        var employee = new Employee
        {
            Id = Guid.NewGuid(),
            EmployeeNumber = Guid.NewGuid().ToString("N")[..8],
            Username = $"test-{Guid.NewGuid():N}",
            DisplayName = name,
            WorkEmail = $"{Guid.NewGuid():N}@example.test",
            EmploymentStatus = EmploymentStatus.Active,
            HiredAt = now,
            ActivatedAt = now,
            CreatedAt = now,
            UpdatedAt = now,
            RowVersion = Guid.NewGuid(),
        };
        database.Employees.Add(employee);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        return employee;
    }

    private static async Task<bool> TableExistsAsync(InternalSystemDbContext database, string tableName)
    {
        await using var command = database.Database.GetDbConnection().CreateCommand();
        if (command.Connection!.State != System.Data.ConnectionState.Open)
        {
            await command.Connection.OpenAsync(TestContext.Current.CancellationToken);
        }

        command.CommandText =
            """
            SELECT EXISTS (
              SELECT 1
              FROM information_schema.tables
              WHERE table_schema = 'internal' AND table_name = @tableName
            )
            """;
        var parameter = command.CreateParameter();
        parameter.ParameterName = "tableName";
        parameter.Value = tableName;
        command.Parameters.Add(parameter);
        return (bool)(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken))!;
    }

    private static async Task<List<string>> ReadTextColumnAsync(InternalSystemDbContext database, string sql)
    {
        await using var command = database.Database.GetDbConnection().CreateCommand();
        if (command.Connection!.State != System.Data.ConnectionState.Open)
        {
            await command.Connection.OpenAsync(TestContext.Current.CancellationToken);
        }

        command.CommandText = sql;
        var values = new List<string>();
        await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
        while (await reader.ReadAsync(TestContext.Current.CancellationToken))
        {
            values.Add(reader.GetString(0));
        }

        return values;
    }

    private static PostgresException? FindPostgresException(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException!)
        {
            if (current is PostgresException postgres)
            {
                return postgres;
            }
        }

        return null;
    }
}
