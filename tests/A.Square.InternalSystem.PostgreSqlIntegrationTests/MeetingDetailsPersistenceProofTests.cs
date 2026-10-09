using System.Collections.Immutable;
using System.Data.Common;
using System.Text.Json;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Calendar.Application;
using A.Square.InternalSystem.Calendar.Domain;
using A.Square.InternalSystem.MeetingDetails.Application;
using A.Square.InternalSystem.MeetingDetails.Domain;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence;
using A.Square.InternalSystem.SharedAudit.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using A.Square.InternalSystem.Domain.Abstractions.Authorization;

namespace A.Square.InternalSystem.PostgreSqlIntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class MeetingDetailsPersistenceProofTests(PostgreSqlFixture fixture) : IAsyncLifetime
{
    private PostgreSqlTestDatabase _testDatabase = null!;

    public async ValueTask InitializeAsync() =>
        _testDatabase = await fixture.CreateTestDatabaseAsync(TestContext.Current.CancellationToken);

    public ValueTask DisposeAsync() =>
        _testDatabase is null ? ValueTask.CompletedTask : _testDatabase.DisposeAsync();

    [Fact]
    public async Task ReworkMeetingDetailsAppendOnly_migration_creates_tables_and_ratified_indexes_only()
    {
        await using var database = _testDatabase.CreateDbContext();
        var applied = await database.Database.GetAppliedMigrationsAsync(TestContext.Current.CancellationToken);
        Assert.Contains(applied, id => id.Contains("AddMeetingDetails", StringComparison.Ordinal));
        Assert.Contains(applied, id => id.Contains("ReworkMeetingDetailsAppendOnly", StringComparison.Ordinal));

        await using var connection = database.Database.GetDbConnection();
        if (connection.State != System.Data.ConnectionState.Open)
        {
            await connection.OpenAsync(TestContext.Current.CancellationToken);
        }

        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT indexname
            FROM pg_indexes
            WHERE schemaname = 'internal'
              AND tablename IN (
                'meeting_details',
                'meeting_notes',
                'meeting_discussion_points',
                'meeting_decisions',
                'meeting_action_items')
            ORDER BY indexname;
            """;
        var indexes = new List<string>();
        await using (var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken))
        {
            while (await reader.ReadAsync(TestContext.Current.CancellationToken))
            {
                indexes.Add(reader.GetString(0));
            }
        }

        Assert.Equal(
            [
                "pk_meeting_action_items",
                "pk_meeting_decisions",
                "pk_meeting_details",
                "pk_meeting_discussion_points",
                "pk_meeting_notes",
                "uq_meeting_details_calendar_entry_id",
                "ux_meeting_action_items_active_order",
                "ux_meeting_decisions_active_order",
                "ux_meeting_discussion_points_active_order",
                "ux_meeting_notes_active_order",
            ],
            indexes);
        Assert.DoesNotContain(indexes, name => name.Contains("recorded_by", StringComparison.Ordinal));
        Assert.DoesNotContain(indexes, name => name.Contains("owner_employee", StringComparison.Ordinal));
        Assert.DoesNotContain(indexes, name => name.Contains("author_employee", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Visibility_qualified_parent_lock_sql_includes_visibility_before_for_update()
    {
        var capture = new SqlCaptureInterceptor();
        var forUpdate = new MeetingDetailsForUpdateCommandInterceptor();
        await using var database = _testDatabase.CreateDbContext(forUpdate, capture);

        var creator = await SeedEmployeeAsync(database, "Client Creator", committee: true);
        var outsider = await SeedEmployeeAsync(database, "Outsider");
        var entry = NewClientMeeting(creator.Id);
        database.CalendarEntries.Add(entry);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        database.ChangeTracker.Clear();

        var outsiderContext = ActiveContext(outsider.Id);
        var access = new DatabaseCalendarMeetingDetailsParentAccess(database);
        await using var tx = await database.Database.BeginTransactionAsync(TestContext.Current.CancellationToken);
        capture.Commands.Clear();
        var hidden = await access.LockVisibleParentForMutationAsync(
            entry.Id,
            outsiderContext,
            TestContext.Current.CancellationToken);
        Assert.Null(hidden);

        var lockSql = Assert.Single(
            capture.Commands,
            sql => sql.Contains(MeetingDetailsForUpdateCommandInterceptor.ParentForUpdateTag, StringComparison.Ordinal));
        Assert.Contains("FOR UPDATE", lockSql, StringComparison.OrdinalIgnoreCase);
        var forUpdateIndex = lockSql.IndexOf("FOR UPDATE", StringComparison.OrdinalIgnoreCase);
        // Non-CEO visibility folds ClientMeeting behind a compile-time false; remaining entry_type
        // predicates must still appear in SQL ahead of FOR UPDATE (never unqualified id lock).
        var visibilityIndex = lockSql.IndexOf("entry_type", StringComparison.OrdinalIgnoreCase);
        Assert.True(visibilityIndex >= 0, $"Expected visibility predicates in SQL: {lockSql}");
        Assert.True(visibilityIndex < forUpdateIndex, $"Expected visibility before FOR UPDATE: {lockSql}");
        Assert.Null(hidden);

        await tx.RollbackAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Appending_discussion_points_only_inserts_and_never_touches_earlier_rows()
    {
        var forUpdate = new MeetingDetailsForUpdateCommandInterceptor();
        var sqlCapture = new SqlCaptureInterceptor();
        await using var database = _testDatabase.CreateDbContext(forUpdate, sqlCapture);
        var ceo = await SeedEmployeeAsync(database, "Append CEO", roleId: FoundationReferenceData.Roles.CeoId);
        var entry = NewDepartmentMeeting(ceo.Id);
        database.CalendarEntries.Add(entry);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        database.ChangeTracker.Clear();

        var commands = CreateCommands(database, ceo.Id);

        var firstGate = Assert.IsType<MeetingDetailsMutationGateResult.Proceed>(
            await commands.BeginMutationAsync(ceo.Id, entry.Id, TestContext.Current.CancellationToken));
        var firstAdd = await commands.AddDiscussionPointAfterGateAsync(
            ceo.Id,
            firstGate.Parent,
            new MeetingDetailsAddDiscussionPointDocument("First point"),
            TestContext.Current.CancellationToken);
        Assert.IsType<MeetingDetailsAddResult.Success>(firstAdd);

        sqlCapture.Commands.Clear();
        var secondGate = Assert.IsType<MeetingDetailsMutationGateResult.Proceed>(
            await commands.BeginMutationAsync(ceo.Id, entry.Id, TestContext.Current.CancellationToken));
        var secondAdd = await commands.AddDiscussionPointAfterGateAsync(
            ceo.Id,
            secondGate.Parent,
            new MeetingDetailsAddDiscussionPointDocument("Second point"),
            TestContext.Current.CancellationToken);
        Assert.IsType<MeetingDetailsAddResult.Success>(secondAdd);

        // The second append must INSERT its own row and must never UPDATE the discussion points table
        // (no soft-replace, no row reuse): appends are additive, not a replace of the collection. EF may
        // batch the INSERT together with the header's "UPDATE ... meeting_details ..." touch in one
        // round trip, so the UPDATE check looks for that table specifically, not just the word "UPDATE"
        // anywhere in a (possibly multi-statement) command string.
        Assert.Contains(
            sqlCapture.Commands,
            sql =>
                sql.Contains("INSERT INTO internal.meeting_discussion_points", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(
            sqlCapture.Commands,
            sql =>
                sql.Contains("UPDATE internal.meeting_discussion_points", StringComparison.OrdinalIgnoreCase));

        var details = await database.MeetingDetails.AsNoTracking().SingleAsync(
            row => row.CalendarEntryId == entry.Id,
            TestContext.Current.CancellationToken);
        var points = await database.MeetingDiscussionPoints
            .AsNoTracking()
            .Where(row => row.MeetingDetailsId == details.Id)
            .OrderBy(row => row.DisplayOrder)
            .ToListAsync(TestContext.Current.CancellationToken);
        Assert.Equal(["First point", "Second point"], points.Select(row => row.Content));
        Assert.All(points, row => Assert.Equal(ceo.Id, row.AuthorEmployeeId));
        Assert.All(points, row => Assert.Null(row.RemovedAt));
    }

    [Fact]
    public async Task Shared_audit_writer_enforces_meeting_details_item_added_and_denied_contracts()
    {
        await using var database = _testDatabase.CreateDbContext();
        var actor = await SeedEmployeeAsync(database, "MD Audit Writer");
        var writer = new SharedAuditEventWriter(database);
        var resourceId = Guid.NewGuid();
        var detailsId = Guid.NewGuid();
        var itemId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        var cancellationToken = TestContext.Current.CancellationToken;

        // Wrong resource binding (calendar_entry_id != resource_id) is rejected.
        using var wrongBinding = MeetingDetailsAuditSnapshots.BuildItemAddedMetadata(
            Guid.NewGuid(),
            detailsId,
            itemId,
            "DepartmentMeeting",
            MeetingDetailsItemKinds.Note,
            actor.Id);
        await Assert.ThrowsAsync<ArgumentException>(() => writer.AppendAsync(
            new SharedAuditEventAppendRequest(
                Guid.NewGuid(),
                actor.Id,
                MeetingDetailsAuditCodes.ModuleCode,
                MeetingDetailsAuditCodes.MeetingDetailsItemAdded,
                MeetingDetailsAuditCodes.ResourceType,
                resourceId,
                SharedAuditOutcomes.Succeeded,
                BeforeSnapshot: null,
                wrongBinding,
                MeetingDetailsAuditCodes.SnapshotSchemaVersion,
                now),
            cancellationToken));

        // author_employee_id must equal actor_employee_id.
        using var wrongAuthor = MeetingDetailsAuditSnapshots.BuildItemAddedMetadata(
            resourceId,
            detailsId,
            itemId,
            "DepartmentMeeting",
            MeetingDetailsItemKinds.Note,
            Guid.NewGuid());
        await Assert.ThrowsAsync<ArgumentException>(() => writer.AppendAsync(
            new SharedAuditEventAppendRequest(
                Guid.NewGuid(),
                actor.Id,
                MeetingDetailsAuditCodes.ModuleCode,
                MeetingDetailsAuditCodes.MeetingDetailsItemAdded,
                MeetingDetailsAuditCodes.ResourceType,
                resourceId,
                SharedAuditOutcomes.Succeeded,
                BeforeSnapshot: null,
                wrongAuthor,
                MeetingDetailsAuditCodes.SnapshotSchemaVersion,
                now),
            cancellationToken));

        // Unknown item_kind is rejected.
        using var unknownKind = JsonDocument.Parse(
            $$"""
            {
              "calendar_entry_id":"{{resourceId}}",
              "meeting_details_id":"{{detailsId}}",
              "item_id":"{{itemId}}",
              "entry_type":"DepartmentMeeting",
              "item_kind":"NotAKind",
              "author_employee_id":"{{actor.Id}}"
            }
            """);
        await Assert.ThrowsAsync<ArgumentException>(() => writer.AppendAsync(
            new SharedAuditEventAppendRequest(
                Guid.NewGuid(),
                actor.Id,
                MeetingDetailsAuditCodes.ModuleCode,
                MeetingDetailsAuditCodes.MeetingDetailsItemAdded,
                MeetingDetailsAuditCodes.ResourceType,
                resourceId,
                SharedAuditOutcomes.Succeeded,
                BeforeSnapshot: null,
                unknownKind,
                MeetingDetailsAuditCodes.SnapshotSchemaVersion,
                now),
            cancellationToken));

        using var valid = MeetingDetailsAuditSnapshots.BuildItemAddedMetadata(
            resourceId,
            detailsId,
            itemId,
            "DepartmentMeeting",
            MeetingDetailsItemKinds.Note,
            actor.Id);
        await writer.AppendAsync(
            new SharedAuditEventAppendRequest(
                Guid.NewGuid(),
                actor.Id,
                MeetingDetailsAuditCodes.ModuleCode,
                MeetingDetailsAuditCodes.MeetingDetailsItemAdded,
                MeetingDetailsAuditCodes.ResourceType,
                resourceId,
                SharedAuditOutcomes.Succeeded,
                BeforeSnapshot: null,
                valid,
                MeetingDetailsAuditCodes.SnapshotSchemaVersion,
                now),
            cancellationToken);

        await Assert.ThrowsAsync<ArgumentException>(() => writer.AppendAsync(
            new SharedAuditEventAppendRequest(
                Guid.NewGuid(),
                actor.Id,
                MeetingDetailsAuditCodes.ModuleCode,
                MeetingDetailsAuditCodes.MeetingDetailsManageDenied,
                MeetingDetailsAuditCodes.ResourceType,
                resourceId,
                SharedAuditOutcomes.Succeeded,
                null,
                null,
                null,
                now),
            cancellationToken));

        await writer.AppendAsync(
            new SharedAuditEventAppendRequest(
                Guid.NewGuid(),
                actor.Id,
                MeetingDetailsAuditCodes.ModuleCode,
                MeetingDetailsAuditCodes.MeetingDetailsManageDenied,
                MeetingDetailsAuditCodes.ResourceType,
                resourceId,
                SharedAuditOutcomes.Denied,
                null,
                null,
                null,
                now),
            cancellationToken);

        await database.SaveChangesAsync(cancellationToken);
        Assert.Equal(2, await database.SharedAuditEvents.CountAsync(cancellationToken));
    }

    [Fact]
    public async Task Check_constraints_uniqueness_hard_delete_fks_and_upgrade_inventory()
    {
        await using var database = _testDatabase.CreateDbContext();
        var ceo = await SeedEmployeeAsync(database, "MD Constraint CEO", roleId: FoundationReferenceData.Roles.CeoId);
        var entry = NewDepartmentMeeting(ceo.Id);
        database.CalendarEntries.Add(entry);
        var createdAt = DateTimeOffset.UtcNow;
        var details = new MeetingDetailsAggregate(Guid.NewGuid(), entry.Id, createdAt, createdAt, Guid.NewGuid());
        database.MeetingDetails.Add(details);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        database.ChangeTracker.Clear();

        await Assert.ThrowsAsync<DbUpdateException>(async () =>
        {
            database.MeetingDetails.Add(new MeetingDetailsAggregate(Guid.NewGuid(), entry.Id, createdAt, createdAt, Guid.NewGuid()));
            await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        });
        database.ChangeTracker.Clear();

        var chronologyEntry = NewDepartmentMeeting(ceo.Id);
        database.CalendarEntries.Add(chronologyEntry);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        database.ChangeTracker.Clear();

        await Assert.ThrowsAsync<DbUpdateException>(async () =>
        {
            database.MeetingDetails.Add(new MeetingDetailsAggregate(
                Guid.NewGuid(),
                chronologyEntry.Id,
                createdAt.AddHours(1),
                createdAt,
                Guid.NewGuid()));
            await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        });
        database.ChangeTracker.Clear();

        var connection = database.Database.GetDbConnection();
        if (connection.State != System.Data.ConnectionState.Open)
        {
            await connection.OpenAsync(TestContext.Current.CancellationToken);
        }

        await using (var badChronology = connection.CreateCommand())
        {
            badChronology.CommandText = """
                INSERT INTO internal.meeting_details
                  (id, calendar_entry_id, created_at, updated_at, row_version)
                VALUES
                  (@id, @entry_id, @created_at, @updated_at, @row_version);
                """;
            AddGuid(badChronology, "id", Guid.NewGuid());
            AddGuid(badChronology, "entry_id", chronologyEntry.Id);
            AddTimestamp(badChronology, "created_at", createdAt);
            AddTimestamp(badChronology, "updated_at", createdAt.AddMinutes(-1));
            AddGuid(badChronology, "row_version", Guid.NewGuid());
            var chronologyEx = await Assert.ThrowsAsync<PostgresException>(async () =>
                await badChronology.ExecuteNonQueryAsync(TestContext.Current.CancellationToken));
            Assert.Equal("23514", chronologyEx.SqlState);
        }

        await using (var nullUpdated = connection.CreateCommand())
        {
            nullUpdated.CommandText = """
                INSERT INTO internal.meeting_details
                  (id, calendar_entry_id, created_at, updated_at, row_version)
                VALUES
                  (@id, @entry_id, @created_at, NULL, @row_version);
                """;
            AddGuid(nullUpdated, "id", Guid.NewGuid());
            AddGuid(nullUpdated, "entry_id", chronologyEntry.Id);
            AddTimestamp(nullUpdated, "created_at", createdAt);
            AddGuid(nullUpdated, "row_version", Guid.NewGuid());
            var nullEx = await Assert.ThrowsAsync<PostgresException>(async () =>
                await nullUpdated.ExecuteNonQueryAsync(TestContext.Current.CancellationToken));
            Assert.Equal("23502", nullEx.SqlState);
        }

        await using (var fkCommand = connection.CreateCommand())
        {
            fkCommand.CommandText = """
                SELECT tc.constraint_name
                FROM information_schema.table_constraints tc
                WHERE tc.table_schema = 'internal'
                  AND tc.constraint_type = 'FOREIGN KEY'
                  AND tc.table_name IN (
                    'meeting_details',
                    'meeting_notes',
                    'meeting_discussion_points',
                    'meeting_decisions',
                    'meeting_action_items')
                ORDER BY tc.constraint_name;
                """;
            var fks = new List<string>();
            await using var reader = await fkCommand.ExecuteReaderAsync(TestContext.Current.CancellationToken);
            while (await reader.ReadAsync(TestContext.Current.CancellationToken))
            {
                fks.Add(reader.GetString(0));
            }

            Assert.Equal(
                [
                    "fk_meeting_action_items_author_employee",
                    "fk_meeting_action_items_meeting_details",
                    "fk_meeting_action_items_owner_employee",
                    "fk_meeting_decisions_author_employee",
                    "fk_meeting_decisions_meeting_details",
                    "fk_meeting_details_calendar_entry",
                    "fk_meeting_discussion_points_author_employee",
                    "fk_meeting_discussion_points_meeting_details",
                    "fk_meeting_notes_author_employee",
                    "fk_meeting_notes_meeting_details",
                ],
                fks);
        }

        var tracked = await database.MeetingDetails.SingleAsync(
            row => row.Id == details.Id,
            TestContext.Current.CancellationToken);
        database.MeetingDetails.Remove(tracked);
        var hardDeleteEx = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            database.SaveChangesAsync(TestContext.Current.CancellationToken));
        Assert.Contains("Hard deletion", hardDeleteEx.Message, StringComparison.OrdinalIgnoreCase);
        database.ChangeTracker.Clear();
        Assert.True(await database.MeetingDetails.AnyAsync(row => row.Id == details.Id, TestContext.Current.CancellationToken));

        await using var upgradeDatabase = await fixture.CreateTestDatabaseAsync(
            "20260924232813_AddCalendar",
            TestContext.Current.CancellationToken);
        await using (var before = upgradeDatabase.CreateDbContext())
        {
            var appliedBefore = await before.Database.GetAppliedMigrationsAsync(TestContext.Current.CancellationToken);
            MigrationHistoryAssert.AppliedThrough(before, appliedBefore, "20260924232813_AddCalendar");
            Assert.False(await TableExistsAsync(before, "meeting_details"));
        }

        await upgradeDatabase.MigrateToAsync(targetMigration: null, TestContext.Current.CancellationToken);
        await using (var after = upgradeDatabase.CreateDbContext())
        {
            var appliedAfter = await after.Database.GetAppliedMigrationsAsync(TestContext.Current.CancellationToken);
            MigrationHistoryAssert.AppliedThrough(after, appliedAfter);
            Assert.Contains(appliedAfter, id => id.Contains("AddMeetingDetails", StringComparison.Ordinal));
            Assert.Contains(appliedAfter, id => id.Contains("ReworkMeetingDetailsAppendOnly", StringComparison.Ordinal));
            Assert.True(await TableExistsAsync(after, "meeting_details"));
            Assert.True(await TableExistsAsync(after, "meeting_notes"));
            Assert.True(await TableExistsAsync(after, "meeting_discussion_points"));
            Assert.True(await TableExistsAsync(after, "meeting_decisions"));
            Assert.True(await TableExistsAsync(after, "meeting_action_items"));
        }
    }

    [Fact]
    public async Task Audit_failure_rolls_back_meeting_details_append()
    {
        await using var setup = _testDatabase.CreateDbContext();
        var ceo = await SeedEmployeeAsync(setup, "MD Audit Fail CEO", roleId: FoundationReferenceData.Roles.CeoId);
        var entry = NewDepartmentMeeting(ceo.Id);
        setup.CalendarEntries.Add(entry);
        await setup.SaveChangesAsync(TestContext.Current.CancellationToken);

        await InstallAuditInsertFailureTriggerAsync(setup);
        try
        {
            await using var mutate = _testDatabase.CreateDbContext(new MeetingDetailsForUpdateCommandInterceptor());
            var commands = CreateCommands(mutate, ceo.Id);

            var gate = await commands.BeginMutationAsync(ceo.Id, entry.Id, TestContext.Current.CancellationToken);
            var proceed = Assert.IsType<MeetingDetailsMutationGateResult.Proceed>(gate);
            var exception = await Assert.ThrowsAnyAsync<Exception>(() =>
                commands.AddNoteAfterGateAsync(
                    ceo.Id,
                    proceed.Parent,
                    new MeetingDetailsAddNoteDocument("Should roll back"),
                    TestContext.Current.CancellationToken));
            Assert.Contains("test_fail_shared_audit_insert", exception.ToString(), StringComparison.Ordinal);
        }
        finally
        {
            await using var cleanup = _testDatabase.CreateDbContext();
            await RemoveAuditInsertFailureTriggerAsync(cleanup);
        }

        await using var verify = _testDatabase.CreateDbContext();
        Assert.False(await verify.MeetingDetails.AnyAsync(
            row => row.CalendarEntryId == entry.Id,
            TestContext.Current.CancellationToken));
        Assert.Equal(
            0,
            await verify.SharedAuditEvents.CountAsync(
                item =>
                    item.ResourceId == entry.Id &&
                    item.ActionCode == MeetingDetailsAuditCodes.MeetingDetailsItemAdded,
                TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Audit_failure_rolls_back_a_second_append_but_keeps_the_first()
    {
        Guid ceoId;
        Guid entryId;
        Guid detailsId;
        await using (var setup = _testDatabase.CreateDbContext(new MeetingDetailsForUpdateCommandInterceptor()))
        {
            var ceo = await SeedEmployeeAsync(setup, "MD Audit Fail Second Append CEO", roleId: FoundationReferenceData.Roles.CeoId);
            ceoId = ceo.Id;
            var entry = NewDepartmentMeeting(ceo.Id);
            entryId = entry.Id;
            setup.CalendarEntries.Add(entry);
            await setup.SaveChangesAsync(TestContext.Current.CancellationToken);

            var commands = CreateCommands(setup, ceo.Id);
            var gate = Assert.IsType<MeetingDetailsMutationGateResult.Proceed>(
                await commands.BeginMutationAsync(ceo.Id, entry.Id, TestContext.Current.CancellationToken));
            var firstAdd = Assert.IsType<MeetingDetailsAddResult.Success>(
                await commands.AddDiscussionPointAfterGateAsync(
                    ceo.Id,
                    gate.Parent,
                    new MeetingDetailsAddDiscussionPointDocument("Old A"),
                    TestContext.Current.CancellationToken));
            detailsId = firstAdd.Details.Id;

            await InstallAuditInsertFailureTriggerAsync(setup);
        }

        try
        {
            await using var mutate = _testDatabase.CreateDbContext(new MeetingDetailsForUpdateCommandInterceptor());
            var commands = CreateCommands(mutate, ceoId);
            var gate = await commands.BeginMutationAsync(ceoId, entryId, TestContext.Current.CancellationToken);
            var proceed = Assert.IsType<MeetingDetailsMutationGateResult.Proceed>(gate);
            var exception = await Assert.ThrowsAnyAsync<Exception>(() =>
                commands.AddDiscussionPointAfterGateAsync(
                    ceoId,
                    proceed.Parent,
                    new MeetingDetailsAddDiscussionPointDocument("New B"),
                    TestContext.Current.CancellationToken));
            Assert.Contains("test_fail_shared_audit_insert", exception.ToString(), StringComparison.Ordinal);
        }
        finally
        {
            await using var cleanup = _testDatabase.CreateDbContext();
            await RemoveAuditInsertFailureTriggerAsync(cleanup);
        }

        await using (var verify = _testDatabase.CreateDbContext())
        {
            var active = await verify.MeetingDiscussionPoints
                .AsNoTracking()
                .Where(row => row.MeetingDetailsId == detailsId && row.RemovedAt == null)
                .OrderBy(row => row.DisplayOrder)
                .Select(row => row.Content)
                .ToListAsync(TestContext.Current.CancellationToken);
            Assert.Equal(["Old A"], active);
            Assert.Equal(
                1,
                await verify.SharedAuditEvents.CountAsync(
                    item =>
                        item.ResourceId == entryId &&
                        item.ActionCode == MeetingDetailsAuditCodes.MeetingDetailsItemAdded,
                    TestContext.Current.CancellationToken));
        }

        await using var recover = _testDatabase.CreateDbContext(new MeetingDetailsForUpdateCommandInterceptor());
        var recoverCommands = CreateCommands(recover, ceoId);
        var recoverGate = Assert.IsType<MeetingDetailsMutationGateResult.Proceed>(
            await recoverCommands.BeginMutationAsync(ceoId, entryId, TestContext.Current.CancellationToken));
        var recoverResult = Assert.IsType<MeetingDetailsAddResult.Success>(
            await recoverCommands.AddDiscussionPointAfterGateAsync(
                ceoId,
                recoverGate.Parent,
                new MeetingDetailsAddDiscussionPointDocument("New B"),
                TestContext.Current.CancellationToken));
        Assert.Equal(["Old A", "New B"], recoverResult.Details.DiscussionPoints.Select(point => point.Content));

        await using var after = _testDatabase.CreateDbContext();
        Assert.Equal(
            2,
            await after.SharedAuditEvents.CountAsync(
                item =>
                    item.ResourceId == entryId &&
                    item.ActionCode == MeetingDetailsAuditCodes.MeetingDetailsItemAdded,
                TestContext.Current.CancellationToken));
    }

    private static DatabaseMeetingDetailsCommandService CreateCommands(InternalSystemDbContext database, Guid ceoId) =>
        new(
            database,
            new FixedEmployeeResolver(
                ActiveContext(ceoId, new ActiveRoleGrant(RoleCodes.CEO, null))),
            new FixedIdentityAccessor(ceoId.ToString("N")),
            new DatabaseCalendarMeetingDetailsParentAccess(database),
            new SharedAuditEventWriter(database),
            TimeProvider.System);

    private static async Task InstallAuditInsertFailureTriggerAsync(InternalSystemDbContext database) =>
        await ExecuteSqlAsync(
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

    private static async Task RemoveAuditInsertFailureTriggerAsync(InternalSystemDbContext database) =>
        await ExecuteSqlAsync(
            database,
            """
            DROP TRIGGER IF EXISTS trg_test_fail_shared_audit_insert ON internal.shared_audit_events;
            DROP FUNCTION IF EXISTS internal.test_fail_shared_audit_insert();
            """);

    private static async Task ExecuteSqlAsync(InternalSystemDbContext database, string sql)
    {
        var connection = database.Database.GetDbConnection();
        if (connection.State != System.Data.ConnectionState.Open)
        {
            await connection.OpenAsync(TestContext.Current.CancellationToken);
        }

        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }

    private static async Task<bool> TableExistsAsync(InternalSystemDbContext database, string tableName)
    {
        var connection = database.Database.GetDbConnection();
        if (connection.State != System.Data.ConnectionState.Open)
        {
            await connection.OpenAsync(TestContext.Current.CancellationToken);
        }

        await using var command = connection.CreateCommand();
        command.CommandText =
            "SELECT EXISTS (SELECT 1 FROM information_schema.tables WHERE table_schema = 'internal' AND table_name = @name)";
        var parameter = command.CreateParameter();
        parameter.ParameterName = "name";
        parameter.Value = tableName;
        command.Parameters.Add(parameter);
        return (bool)(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken))!;
    }

    private static void AddGuid(DbCommand command, string name, Guid value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }

    private static void AddTimestamp(DbCommand command, string name, DateTimeOffset value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }

    private static CalendarEntry NewClientMeeting(Guid creatorId) =>
        new(
            Guid.NewGuid(),
            CalendarEntryTypes.ClientMeeting,
            "Hidden Client",
            null,
            null,
            null,
            "Acme",
            false,
            null,
            null,
            DateTimeOffset.UtcNow.AddDays(1),
            DateTimeOffset.UtcNow.AddDays(1).AddHours(1),
            "Etc/UTC",
            CalendarLocationTypes.Online,
            null,
            "https://example.test/meet",
            CalendarEntryStatuses.Scheduled,
            creatorId,
            null,
            null,
            null,
            null,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow,
            Guid.NewGuid());

    private static CalendarEntry NewDepartmentMeeting(Guid creatorId) =>
        new(
            Guid.NewGuid(),
            CalendarEntryTypes.DepartmentMeeting,
            "Dept Meeting",
            null,
            null,
            FoundationReferenceData.Departments.MarketingId,
            null,
            true,
            new DateOnly(2026, 10, 1),
            new DateOnly(2026, 10, 1),
            null,
            null,
            null,
            CalendarLocationTypes.Unspecified,
            null,
            null,
            CalendarEntryStatuses.Scheduled,
            creatorId,
            null,
            null,
            null,
            null,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow,
            Guid.NewGuid());

    private static async Task<Employee> SeedEmployeeAsync(
        InternalSystemDbContext database,
        string displayName,
        Guid? roleId = null,
        bool committee = false)
    {
        var employee = new Employee
        {
            Id = Guid.NewGuid(),
            EmployeeNumber = Guid.NewGuid().ToString("N"),
            Username = $"test-{Guid.NewGuid():N}",
            DisplayName = displayName,
            WorkEmail = $"{Guid.NewGuid():N}@example.test",
            EmploymentStatus = EmploymentStatus.Active,
            HiredAt = DateTimeOffset.UtcNow,
            ActivatedAt = DateTimeOffset.UtcNow,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
        };
        database.Employees.Add(employee);

        if (roleId is not null)
        {
            var now = DateTimeOffset.UtcNow;
            if (roleId == FoundationReferenceData.Roles.CeoId)
            {
                var activeCeoAssignments = await database.EmployeeRoleAssignments
                    .Where(assignment =>
                        assignment.RoleId == FoundationReferenceData.Roles.CeoId &&
                        assignment.EndedAt == null)
                    .ToListAsync(TestContext.Current.CancellationToken);
                foreach (var assignment in activeCeoAssignments)
                {
                    assignment.EndedAt = now;
                }
            }

            database.EmployeeRoleAssignments.Add(new EmployeeRoleAssignment
            {
                Id = Guid.NewGuid(),
                EmployeeId = employee.Id,
                RoleId = roleId.Value,
                ScopeDepartmentId = null,
                StartedAt = now,
                AssignedByEmployeeId = employee.Id,
                CreatedAt = now,
            });
        }

        if (committee)
        {
            database.OrganizationalGroupMemberships.Add(new OrganizationalGroupMembership
            {
                Id = Guid.NewGuid(),
                OrganizationalGroupId = FoundationReferenceData.OrganizationalGroups.AdministrationCommitteeId,
                EmployeeId = employee.Id,
                StartedAt = DateTimeOffset.UtcNow,
                AssignedByEmployeeId = employee.Id,
                CreatedAt = DateTimeOffset.UtcNow,
            });
        }

        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        return employee;
    }

    private static CurrentEmployeeAuthorizationContext ActiveContext(
        Guid employeeId,
        params ActiveRoleGrant[] roles) =>
        new(
            employeeId,
            "Active",
            FoundationReferenceData.Departments.MarketingId,
            roles.ToImmutableArray(),
            ImmutableArray<ActiveOrganizationalGroup>.Empty);

    private sealed class SqlCaptureInterceptor : DbCommandInterceptor
    {
        public List<string> Commands { get; } = [];

        public override InterceptionResult<DbDataReader> ReaderExecuting(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result)
        {
            Commands.Add(command.CommandText);
            return base.ReaderExecuting(command, eventData, result);
        }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            Commands.Add(command.CommandText);
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }

        public override InterceptionResult<int> NonQueryExecuting(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<int> result)
        {
            Commands.Add(command.CommandText);
            return base.NonQueryExecuting(command, eventData, result);
        }

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            Commands.Add(command.CommandText);
            return base.NonQueryExecutingAsync(command, eventData, result, cancellationToken);
        }
    }

    private sealed class FixedIdentityAccessor(string subjectId) : IExternalRequestIdentityAccessor
    {
        public ValueTask<ExternalRequestIdentity> ReadAsync(CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(new ExternalRequestIdentity(
                true,
                "test-provider",
                "test-tenant",
                subjectId));
    }

    private sealed class FixedEmployeeResolver(CurrentEmployeeAuthorizationContext context)
        : ICurrentEmployeeContextResolver
    {
        public Task<CurrentEmployeeAuthorizationContext?> ResolveAsync(
            ExternalRequestIdentity identity,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<CurrentEmployeeAuthorizationContext?>(context);
    }
}
