using System.Text.Json;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence;
using A.Square.InternalSystem.Profiles.Application;
using A.Square.InternalSystem.SharedAudit.Domain;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace A.Square.InternalSystem.PostgreSqlIntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class SharedAuditFoundationTests(PostgreSqlFixture fixture) : IAsyncLifetime
{
    private PostgreSqlTestDatabase _testDatabase = null!;

    public async ValueTask InitializeAsync() =>
        _testDatabase = await fixture.CreateTestDatabaseAsync(TestContext.Current.CancellationToken);

    public ValueTask DisposeAsync() =>
        _testDatabase is null ? ValueTask.CompletedTask : _testDatabase.DisposeAsync();

    [Fact]
    public async Task Shared_audit_schema_types_constraints_and_indexes_exist()
    {
        await using var database = _testDatabase.CreateDbContext();
        var columns = await ReadRows(
            database,
            """
            SELECT column_name || ':' || data_type
            FROM information_schema.columns
            WHERE table_schema = 'internal' AND table_name = 'shared_audit_events'
            ORDER BY ordinal_position
            """);
        Assert.Contains("id:uuid", columns);
        Assert.Contains("occurred_at:timestamp with time zone", columns);
        Assert.Contains("correlation_id:uuid", columns);
        Assert.Contains("actor_employee_id:uuid", columns);
        Assert.Contains("module_code:character varying", columns);
        Assert.Contains("action_code:character varying", columns);
        Assert.Contains("resource_type:character varying", columns);
        Assert.Contains("resource_id:uuid", columns);
        Assert.Contains("outcome:character varying", columns);
        Assert.Contains("before_snapshot:jsonb", columns);
        Assert.Contains("after_snapshot:jsonb", columns);
        Assert.Contains("snapshot_schema_version:integer", columns);

        var names = await ReadSchemaObjectNames(database);
        foreach (var required in new[]
                 {
                     "pk_shared_audit_events",
                     "fk_shared_audit_events_actor_employee",
                     "ck_shared_audit_events_outcome",
                     "ck_shared_audit_events_module_code",
                     "ck_shared_audit_events_action_code",
                     "ck_shared_audit_events_resource_type",
                     "ck_shared_audit_events_snapshot_objects",
                     "ck_shared_audit_events_snapshot_schema_version",
                     "ix_shared_audit_events_occurred_at",
                     "ix_shared_audit_events_actor_occurred",
                     "ix_shared_audit_events_resource",
                     "ix_shared_audit_events_correlation_id",
                 })
        {
            Assert.Contains(required, names);
        }

        var actorDeleteRule = await ReadSingleScalar(
            database,
            """
            SELECT r.confdeltype
            FROM pg_constraint r
            JOIN pg_class c ON c.oid = r.conrelid
            JOIN pg_namespace n ON n.oid = c.relnamespace
            WHERE n.nspname = 'internal'
              AND c.relname = 'shared_audit_events'
              AND r.conname = 'fk_shared_audit_events_actor_employee'
            """);
        Assert.Equal("r", actorDeleteRule); // RESTRICT

        var resourceForeignKeys = await ReadRows(
            database,
            """
            SELECT conname
            FROM pg_constraint r
            JOIN pg_class c ON c.oid = r.conrelid
            JOIN pg_namespace n ON n.oid = c.relnamespace
            JOIN unnest(r.conkey) WITH ORDINALITY AS cols(attnum, ord) ON TRUE
            JOIN pg_attribute a ON a.attrelid = c.oid AND a.attnum = cols.attnum
            WHERE n.nspname = 'internal'
              AND c.relname = 'shared_audit_events'
              AND r.contype = 'f'
              AND a.attname = 'resource_id'
            """);
        Assert.Empty(resourceForeignKeys);
    }

    [Fact]
    public async Task Outcome_snapshot_object_and_schema_version_checks_are_enforced()
    {
        await using var database = _testDatabase.CreateDbContext();
        var actor = await SeedEmployeeAsync(database);

        await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(
            database,
            """
            INSERT INTO internal.shared_audit_events
            (id, occurred_at, correlation_id, actor_employee_id, module_code, action_code, resource_type, resource_id, outcome, before_snapshot, after_snapshot, snapshot_schema_version)
            VALUES (gen_random_uuid(), timezone('utc', now()), gen_random_uuid(), @actor, 'Profiles', 'X', 'EmployeeProfile', NULL, 'Unknown', NULL, NULL, NULL)
            """,
            new NpgsqlParameter<Guid>("actor", actor)));

        await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(
            database,
            """
            INSERT INTO internal.shared_audit_events
            (id, occurred_at, correlation_id, actor_employee_id, module_code, action_code, resource_type, resource_id, outcome, before_snapshot, after_snapshot, snapshot_schema_version)
            VALUES (gen_random_uuid(), timezone('utc', now()), gen_random_uuid(), @actor, 'Profiles', 'X', 'EmployeeProfile', NULL, 'Succeeded', '"not-an-object"'::jsonb, NULL, 1)
            """,
            new NpgsqlParameter<Guid>("actor", actor)));

        // Present snapshot + null schema version must FAIL (explicit IS NOT NULL limb).
        await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(
            database,
            """
            INSERT INTO internal.shared_audit_events
            (id, occurred_at, correlation_id, actor_employee_id, module_code, action_code, resource_type, resource_id, outcome, before_snapshot, after_snapshot, snapshot_schema_version)
            VALUES (gen_random_uuid(), timezone('utc', now()), gen_random_uuid(), @actor, 'Profiles', 'X', 'EmployeeProfile', NULL, 'Succeeded', '{}'::jsonb, NULL, NULL)
            """,
            new NpgsqlParameter<Guid>("actor", actor)));

        await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(
            database,
            """
            INSERT INTO internal.shared_audit_events
            (id, occurred_at, correlation_id, actor_employee_id, module_code, action_code, resource_type, resource_id, outcome, before_snapshot, after_snapshot, snapshot_schema_version)
            VALUES (gen_random_uuid(), timezone('utc', now()), gen_random_uuid(), @actor, 'Profiles', 'X', 'EmployeeProfile', NULL, 'Succeeded', NULL, NULL, 1)
            """,
            new NpgsqlParameter<Guid>("actor", actor)));

        await ExecuteAsync(
            database,
            """
            INSERT INTO internal.shared_audit_events
            (id, occurred_at, correlation_id, actor_employee_id, module_code, action_code, resource_type, resource_id, outcome, before_snapshot, after_snapshot, snapshot_schema_version)
            VALUES (gen_random_uuid(), timezone('utc', now()), gen_random_uuid(), @actor, 'Profiles', 'ProfileUpdateDenied', 'EmployeeProfile', gen_random_uuid(), 'Denied', NULL, NULL, NULL)
            """,
            new NpgsqlParameter<Guid>("actor", actor));

        await ExecuteAsync(
            database,
            """
            INSERT INTO internal.shared_audit_events
            (id, occurred_at, correlation_id, actor_employee_id, module_code, action_code, resource_type, resource_id, outcome, before_snapshot, after_snapshot, snapshot_schema_version)
            VALUES (gen_random_uuid(), timezone('utc', now()), gen_random_uuid(), @actor, 'Profiles', 'ProfileSelfUpdated', 'EmployeeProfile', gen_random_uuid(), 'Succeeded', '{"professional_biography":null}'::jsonb, '{"professional_biography":"x"}'::jsonb, 1)
            """,
            new NpgsqlParameter<Guid>("actor", actor));
    }

    [Fact]
    public async Task Multiple_events_may_share_correlation_id_and_mutations_are_rejected()
    {
        await using var database = _testDatabase.CreateDbContext();
        var actor = await SeedEmployeeAsync(database);
        var correlationId = Guid.NewGuid();

        database.SharedAuditEvents.Add(NewDeniedEvent(actor, correlationId));
        database.SharedAuditEvents.Add(NewDeniedEvent(actor, correlationId));
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        Assert.Equal(2, await database.SharedAuditEvents.CountAsync(x => x.CorrelationId == correlationId, TestContext.Current.CancellationToken));

        var storedId = await database.SharedAuditEvents
            .Where(x => x.CorrelationId == correlationId)
            .Select(x => x.Id)
            .FirstAsync(TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(
            database,
            "UPDATE internal.shared_audit_events SET outcome = 'Succeeded' WHERE id = @id",
            new NpgsqlParameter<Guid>("id", storedId)));
        await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(
            database,
            "DELETE FROM internal.shared_audit_events WHERE id = @id",
            new NpgsqlParameter<Guid>("id", storedId)));

        var searchPath = await ReadSingleScalar(
            database,
            """
            SELECT unnest(proconfig)
            FROM pg_proc p
            JOIN pg_namespace n ON n.oid = p.pronamespace
            WHERE n.nspname = 'internal' AND proname = 'prevent_shared_audit_mutation'
            """);
        Assert.Equal("search_path=pg_catalog", searchPath);
    }

    [Fact]
    public async Task Actor_foreign_key_restricts_employee_hard_delete()
    {
        await using var database = _testDatabase.CreateDbContext();
        var actor = await SeedEmployeeAsync(database);
        database.SharedAuditEvents.Add(NewDeniedEvent(actor, Guid.NewGuid()));
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<PostgresException>(() =>
            database.Database.ExecuteSqlInterpolatedAsync(
                $"DELETE FROM internal.employees WHERE id = {actor}",
                TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Shared_audit_writer_enforces_profiles_contract()
    {
        await using var database = _testDatabase.CreateDbContext();
        var actor = await SeedEmployeeAsync(database);
        var writer = new SharedAuditEventWriter(database);
        var resourceId = actor;

        await Assert.ThrowsAsync<ArgumentException>(() => writer.AppendAsync(
            new SharedAuditEventAppendRequest(
                Guid.NewGuid(),
                actor,
                ProfilesAuditCodes.ModuleCode,
                "UnknownAction",
                ProfilesAuditCodes.ResourceType,
                resourceId,
                SharedAuditOutcomes.Succeeded,
                null,
                null,
                null,
                DateTimeOffset.UtcNow),
            TestContext.Current.CancellationToken));

        await Assert.ThrowsAsync<ArgumentException>(() => writer.AppendAsync(
            new SharedAuditEventAppendRequest(
                Guid.NewGuid(),
                actor,
                ProfilesAuditCodes.ModuleCode,
                ProfilesAuditCodes.ProfileSelfUpdated,
                ProfilesAuditCodes.ResourceType,
                resourceId,
                SharedAuditOutcomes.Denied,
                JsonDocument.Parse("{}"),
                JsonDocument.Parse("{}"),
                1,
                DateTimeOffset.UtcNow),
            TestContext.Current.CancellationToken));

        using var before = JsonDocument.Parse("""{"professional_biography":null,"work_phone":null}""");
        using var after = JsonDocument.Parse("""{"professional_biography":"Hi","work_phone":null}""");
        using var forbidden = JsonDocument.Parse("""{"display_name":"leak"}""");

        await Assert.ThrowsAsync<ArgumentException>(() => writer.AppendAsync(
            new SharedAuditEventAppendRequest(
                Guid.NewGuid(),
                actor,
                ProfilesAuditCodes.ModuleCode,
                ProfilesAuditCodes.ProfileSelfUpdated,
                ProfilesAuditCodes.ResourceType,
                resourceId,
                SharedAuditOutcomes.Succeeded,
                before,
                forbidden,
                ProfilesAuditCodes.SnapshotSchemaVersion,
                DateTimeOffset.UtcNow),
            TestContext.Current.CancellationToken));

        await writer.AppendAsync(
            new SharedAuditEventAppendRequest(
                Guid.NewGuid(),
                actor,
                ProfilesAuditCodes.ModuleCode,
                ProfilesAuditCodes.ProfileSelfUpdated,
                ProfilesAuditCodes.ResourceType,
                resourceId,
                SharedAuditOutcomes.Succeeded,
                before,
                after,
                ProfilesAuditCodes.SnapshotSchemaVersion,
                DateTimeOffset.UtcNow),
            TestContext.Current.CancellationToken);
        await writer.AppendAsync(
            new SharedAuditEventAppendRequest(
                Guid.NewGuid(),
                actor,
                ProfilesAuditCodes.ModuleCode,
                ProfilesAuditCodes.ProfileUpdateDenied,
                ProfilesAuditCodes.ResourceType,
                resourceId,
                SharedAuditOutcomes.Denied,
                null,
                null,
                null,
                DateTimeOffset.UtcNow),
            TestContext.Current.CancellationToken);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        Assert.Equal(2, await database.SharedAuditEvents.CountAsync(TestContext.Current.CancellationToken));
    }

    private static SharedAuditEvent NewDeniedEvent(Guid actorId, Guid correlationId) =>
        new(
            Guid.NewGuid(),
            DateTimeOffset.UtcNow,
            correlationId,
            actorId,
            ProfilesAuditCodes.ModuleCode,
            ProfilesAuditCodes.ProfileUpdateDenied,
            ProfilesAuditCodes.ResourceType,
            Guid.NewGuid(),
            SharedAuditOutcomes.Denied,
            null,
            null,
            null);

    private static async Task<Guid> SeedEmployeeAsync(InternalSystemDbContext database)
    {
        var employee = new Employee
        {
            Id = Guid.NewGuid(),
            EmployeeNumber = Guid.NewGuid().ToString("N"),
            Username = $"test-{Guid.NewGuid():N}",
            DisplayName = "Audit Actor",
            WorkEmail = $"{Guid.NewGuid():N}@example.test",
            EmploymentStatus = EmploymentStatus.Active,
            HiredAt = DateTimeOffset.UtcNow,
            ActivatedAt = DateTimeOffset.UtcNow,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
        };
        database.Employees.Add(employee);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        return employee.Id;
    }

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

    private static async Task<HashSet<string>> ReadSchemaObjectNames(InternalSystemDbContext database)
    {
        var rows = await ReadRows(
            database,
            """
            SELECT indexname FROM pg_indexes WHERE schemaname = 'internal' AND tablename <> '__ef_migrations_history'
            UNION
            SELECT c.conname
            FROM pg_constraint c
            JOIN pg_namespace n ON n.oid = c.connamespace
            JOIN pg_class r ON r.oid = c.conrelid
            WHERE n.nspname = 'internal' AND r.relname <> '__ef_migrations_history'
            """);
        return rows.ToHashSet(StringComparer.Ordinal);
    }

    private static async Task<List<string>> ReadRows(InternalSystemDbContext database, string sql)
    {
        var connection = (NpgsqlConnection)database.Database.GetDbConnection();
        if (connection.State != System.Data.ConnectionState.Open)
        {
            await connection.OpenAsync(TestContext.Current.CancellationToken);
        }

        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        var result = new List<string>();
        await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
        while (await reader.ReadAsync(TestContext.Current.CancellationToken))
        {
            result.Add(reader.IsDBNull(0) ? string.Empty : reader.GetValue(0).ToString() ?? string.Empty);
        }

        return result;
    }

    private static async Task<string> ReadSingleScalar(InternalSystemDbContext database, string sql)
    {
        var rows = await ReadRows(database, sql);
        return Assert.Single(rows);
    }
}
