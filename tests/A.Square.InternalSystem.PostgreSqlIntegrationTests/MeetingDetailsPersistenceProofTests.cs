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
    public async Task AddMeetingDetails_migration_creates_tables_and_ratified_indexes_only()
    {
        await using var database = _testDatabase.CreateDbContext();
        var applied = await database.Database.GetAppliedMigrationsAsync(TestContext.Current.CancellationToken);
        Assert.Contains(applied, id => id.Contains("AddMeetingDetails", StringComparison.Ordinal));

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
                "uq_meeting_details_calendar_entry_id",
                "ux_meeting_action_items_active_order",
                "ux_meeting_decisions_active_order",
                "ux_meeting_discussion_points_active_order",
            ],
            indexes);
        Assert.DoesNotContain(indexes, name => name.Contains("recorded_by", StringComparison.Ordinal));
        Assert.DoesNotContain(indexes, name => name.Contains("owner_employee", StringComparison.Ordinal));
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
    public async Task One_save_soft_replace_nonempty_to_nonempty_reuses_display_order_positions()
    {
        var forUpdate = new MeetingDetailsForUpdateCommandInterceptor();
        var saveCounter = new SaveChangesCountInterceptor();
        var sqlCapture = new SqlCaptureInterceptor();
        await using var database = _testDatabase.CreateDbContext(forUpdate, saveCounter, sqlCapture);
        var ceo = await SeedEmployeeAsync(database, "SoftReplace CEO", roleId: FoundationReferenceData.Roles.CeoId);
        var entry = NewDepartmentMeeting(ceo.Id);
        database.CalendarEntries.Add(entry);
        var details = new MeetingDetailsAggregate(
            Guid.NewGuid(),
            entry.Id,
            "Summary",
            null,
            ceo.Id,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow,
            Guid.NewGuid());
        database.MeetingDetails.Add(details);
        database.MeetingDiscussionPoints.AddRange(
            new MeetingDiscussionPoint(Guid.NewGuid(), details.Id, "Old A", 0, DateTimeOffset.UtcNow),
            new MeetingDiscussionPoint(Guid.NewGuid(), details.Id, "Old B", 1, DateTimeOffset.UtcNow));
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        database.ChangeTracker.Clear();

        var identity = new FixedIdentityAccessor(ceo.Id.ToString("N"));
        var resolver = new FixedEmployeeResolver(
            ActiveContext(ceo.Id, new ActiveRoleGrant(MeetingDetailsAuthorization.CeoRoleCode, null)));
        var parentAccess = new DatabaseCalendarMeetingDetailsParentAccess(database);
        var audit = new SharedAuditEventWriter(database);
        var commands = new DatabaseMeetingDetailsCommandService(
            database,
            resolver,
            identity,
            parentAccess,
            audit,
            TimeProvider.System);

        await InstallDiscussionStatementOrderInstrumentationAsync(database);
        try
        {
            var gate = await commands.BeginMutationAsync(ceo.Id, entry.Id, TestContext.Current.CancellationToken);
            var proceed = Assert.IsType<MeetingDetailsMutationGateResult.Proceed>(gate);
            var loaded = await database.MeetingDetails.SingleAsync(
                row => row.CalendarEntryId == entry.Id,
                TestContext.Current.CancellationToken);

            saveCounter.Reset();
            sqlCapture.Commands.Clear();
            var result = await commands.UpdateAfterGateAsync(
                ceo.Id,
                proceed.Parent,
                new MeetingDetailsPatchDocument(
                    loaded.RowVersion,
                    SummarySpecified: false,
                    Summary: null,
                    AdditionalNotesSpecified: false,
                    AdditionalNotes: null,
                    DiscussionPointsSpecified: true,
                    DiscussionPoints:
                    [
                        new MeetingDetailsDiscussionPointInput("New A"),
                    new MeetingDetailsDiscussionPointInput("New B"),
                    ],
                    DecisionsSpecified: false,
                    Decisions: null,
                    ActionItemsSpecified: false,
                    ActionItems: null),
                TestContext.Current.CancellationToken);

            Assert.IsType<MeetingDetailsUpdateResult.Success>(result);
            Assert.Equal(1, saveCounter.Count);

            var orderedOps = new List<string>();
            var connection = database.Database.GetDbConnection();
            if (connection.State != System.Data.ConnectionState.Open)
            {
                await connection.OpenAsync(TestContext.Current.CancellationToken);
            }

            await using (var orderCommand = connection.CreateCommand())
            {
                orderCommand.Transaction = database.Database.CurrentTransaction?.GetDbTransaction();
                orderCommand.CommandText =
                    "SELECT op FROM internal.test_md_discussion_stmt_log ORDER BY id";
                await using var reader = await orderCommand.ExecuteReaderAsync(TestContext.Current.CancellationToken);
                while (await reader.ReadAsync(TestContext.Current.CancellationToken))
                {
                    orderedOps.Add(reader.GetString(0));
                }
            }

            Assert.True(
                orderedOps.Count >= 2,
                $"Expected soft-remove and insert log rows; got: [{string.Join(", ", orderedOps)}]");
            var firstSoftRemove = orderedOps.FindIndex(op => op == "soft_remove_update");
            var firstInsert = orderedOps.FindIndex(op => op == "replacement_insert");
            Assert.True(firstSoftRemove >= 0, $"Expected soft_remove_update among: [{string.Join(", ", orderedOps)}]");
            Assert.True(firstInsert >= 0, $"Expected replacement_insert among: [{string.Join(", ", orderedOps)}]");
            Assert.True(
                firstSoftRemove < firstInsert,
                $"Expected soft_remove_update before replacement_insert; order=[{string.Join(", ", orderedOps)}]");

            var discussionMutationSql = sqlCapture.Commands
                .Where(sql =>
                    sql.Contains("meeting_discussion_points", StringComparison.OrdinalIgnoreCase) &&
                    (sql.Contains("UPDATE", StringComparison.OrdinalIgnoreCase) ||
                     sql.Contains("INSERT", StringComparison.OrdinalIgnoreCase)))
                .ToList();
            Assert.NotEmpty(discussionMutationSql);

            var softRemoveIndex = discussionMutationSql.FindIndex(sql =>
                sql.Contains("UPDATE", StringComparison.OrdinalIgnoreCase) &&
                sql.Contains("removed_at", StringComparison.OrdinalIgnoreCase));
            Assert.True(softRemoveIndex >= 0, $"Expected soft-remove UPDATE among: {string.Join(" || ", discussionMutationSql)}");

            var insertIndex = discussionMutationSql.FindIndex(sql =>
                sql.Contains("INSERT", StringComparison.OrdinalIgnoreCase) &&
                sql.Contains("meeting_discussion_points", StringComparison.OrdinalIgnoreCase));
            Assert.True(insertIndex >= 0, $"Expected INSERT among: {string.Join(" || ", discussionMutationSql)}");

            if (softRemoveIndex == insertIndex)
            {
                var batch = discussionMutationSql[softRemoveIndex];
                var updatePos = batch.IndexOf("removed_at", StringComparison.OrdinalIgnoreCase);
                var insertPos = batch.IndexOf("INSERT", StringComparison.OrdinalIgnoreCase);
                Assert.True(
                    updatePos >= 0 && insertPos > updatePos,
                    $"Expected UPDATE-before-INSERT in batch: {batch}");
            }
            else
            {
                Assert.True(
                    softRemoveIndex < insertIndex,
                    $"Expected soft-remove UPDATE before INSERT. SQL: {string.Join(" || ", discussionMutationSql)}");
            }

            var active = await database.MeetingDiscussionPoints
                .AsNoTracking()
                .Where(row => row.MeetingDetailsId == details.Id && row.RemovedAt == null)
                .OrderBy(row => row.DisplayOrder)
                .Select(row => row.Content)
                .ToListAsync(TestContext.Current.CancellationToken);
            Assert.Equal(["New A", "New B"], active);

            var removed = await database.MeetingDiscussionPoints
                .AsNoTracking()
                .CountAsync(
                    row => row.MeetingDetailsId == details.Id && row.RemovedAt != null,
                    TestContext.Current.CancellationToken);
            Assert.Equal(2, removed);

            Assert.Equal(
                1,
                await database.SharedAuditEvents.CountAsync(
                    item =>
                        item.ResourceId == entry.Id &&
                        item.ActionCode == MeetingDetailsAuditCodes.MeetingDetailsUpdated,
                    TestContext.Current.CancellationToken));
        }
        finally
        {
            await RemoveDiscussionStatementOrderInstrumentationAsync(database);
        }
    }

    [Fact]
    public async Task Unique_violation_on_uq_meeting_details_calendar_entry_id_maps_to_conflict()
    {
        Guid ceoId;
        Guid entryId;
        await using (var setup = _testDatabase.CreateDbContext())
        {
            var ceo = await SeedEmployeeAsync(setup, "MD Unique Conflict CEO", roleId: FoundationReferenceData.Roles.CeoId);
            ceoId = ceo.Id;
            var entry = NewDepartmentMeeting(ceo.Id);
            entryId = entry.Id;
            setup.CalendarEntries.Add(entry);
            await setup.SaveChangesAsync(TestContext.Current.CancellationToken);
            await InstallMeetingDetailsUniqueViolationTriggerAsync(
                setup,
                "uq_meeting_details_calendar_entry_id",
                sqlState: "23505");
        }

        try
        {
            await using var mutate = _testDatabase.CreateDbContext(new MeetingDetailsForUpdateCommandInterceptor());
            var commands = CreateCommands(mutate, ceoId);
            var gate = Assert.IsType<MeetingDetailsMutationGateResult.Proceed>(
                await commands.BeginMutationAsync(ceoId, entryId, TestContext.Current.CancellationToken));
            var result = await commands.CreateAfterGateAsync(
                ceoId,
                gate.Parent,
                new MeetingDetailsCreateDocument("Should conflict", null, null, null, null),
                TestContext.Current.CancellationToken);
            Assert.IsType<MeetingDetailsCreateResult.Conflict>(result);
        }
        finally
        {
            await using var cleanup = _testDatabase.CreateDbContext();
            await RemoveMeetingDetailsUniqueViolationTriggerAsync(cleanup);
        }

        await using var verify = _testDatabase.CreateDbContext();
        Assert.Equal(
            0,
            await verify.MeetingDetails.CountAsync(
                row => row.CalendarEntryId == entryId,
                TestContext.Current.CancellationToken));
        Assert.Equal(
            0,
            await verify.SharedAuditEvents.CountAsync(
                item =>
                    item.ResourceId == entryId &&
                    item.ActionCode == MeetingDetailsAuditCodes.MeetingDetailsCreated,
                TestContext.Current.CancellationToken));

        await using var recover = _testDatabase.CreateDbContext(new MeetingDetailsForUpdateCommandInterceptor());
        var recoverCommands = CreateCommands(recover, ceoId);
        var recoverGate = Assert.IsType<MeetingDetailsMutationGateResult.Proceed>(
            await recoverCommands.BeginMutationAsync(ceoId, entryId, TestContext.Current.CancellationToken));
        Assert.IsType<MeetingDetailsCreateResult.Success>(
            await recoverCommands.CreateAfterGateAsync(
                ceoId,
                recoverGate.Parent,
                new MeetingDetailsCreateDocument("Recovered create", null, null, null, null),
                TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Unique_violation_with_different_constraint_name_is_not_mapped_to_conflict()
    {
        Guid ceoId;
        Guid entryId;
        await using (var setup = _testDatabase.CreateDbContext())
        {
            var ceo = await SeedEmployeeAsync(setup, "MD Unique Other Constraint CEO", roleId: FoundationReferenceData.Roles.CeoId);
            ceoId = ceo.Id;
            var entry = NewDepartmentMeeting(ceo.Id);
            entryId = entry.Id;
            setup.CalendarEntries.Add(entry);
            await setup.SaveChangesAsync(TestContext.Current.CancellationToken);
            await InstallMeetingDetailsUniqueViolationTriggerAsync(
                setup,
                "uq_some_other_constraint",
                sqlState: "23505");
        }

        try
        {
            await using var mutate = _testDatabase.CreateDbContext(new MeetingDetailsForUpdateCommandInterceptor());
            var commands = CreateCommands(mutate, ceoId);
            var gate = Assert.IsType<MeetingDetailsMutationGateResult.Proceed>(
                await commands.BeginMutationAsync(ceoId, entryId, TestContext.Current.CancellationToken));
            var exception = await Assert.ThrowsAnyAsync<Exception>(() =>
                commands.CreateAfterGateAsync(
                    ceoId,
                    gate.Parent,
                    new MeetingDetailsCreateDocument("Should rethrow", null, null, null, null),
                    TestContext.Current.CancellationToken));
            Assert.DoesNotContain("Meeting details already exist", exception.ToString(), StringComparison.Ordinal);
            Assert.Contains("23505", exception.ToString(), StringComparison.Ordinal);
        }
        finally
        {
            await using var cleanup = _testDatabase.CreateDbContext();
            await RemoveMeetingDetailsUniqueViolationTriggerAsync(cleanup);
        }

        await using var verify = _testDatabase.CreateDbContext();
        Assert.Equal(
            0,
            await verify.MeetingDetails.CountAsync(
                row => row.CalendarEntryId == entryId,
                TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Non_unique_sqlstate_from_meeting_details_insert_is_not_mapped_to_conflict()
    {
        Guid ceoId;
        Guid entryId;
        await using (var setup = _testDatabase.CreateDbContext())
        {
            var ceo = await SeedEmployeeAsync(setup, "MD Nonunique Sqlstate CEO", roleId: FoundationReferenceData.Roles.CeoId);
            ceoId = ceo.Id;
            var entry = NewDepartmentMeeting(ceo.Id);
            entryId = entry.Id;
            setup.CalendarEntries.Add(entry);
            await setup.SaveChangesAsync(TestContext.Current.CancellationToken);
            await InstallMeetingDetailsUniqueViolationTriggerAsync(
                setup,
                "uq_meeting_details_calendar_entry_id",
                sqlState: "23503");
        }

        try
        {
            await using var mutate = _testDatabase.CreateDbContext(new MeetingDetailsForUpdateCommandInterceptor());
            var commands = CreateCommands(mutate, ceoId);
            var gate = Assert.IsType<MeetingDetailsMutationGateResult.Proceed>(
                await commands.BeginMutationAsync(ceoId, entryId, TestContext.Current.CancellationToken));
            var exception = await Assert.ThrowsAnyAsync<Exception>(() =>
                commands.CreateAfterGateAsync(
                    ceoId,
                    gate.Parent,
                    new MeetingDetailsCreateDocument("Should rethrow foreign-key-like", null, null, null, null),
                    TestContext.Current.CancellationToken));
            Assert.DoesNotContain("Meeting details already exist", exception.ToString(), StringComparison.Ordinal);
            Assert.Contains("23503", exception.ToString(), StringComparison.Ordinal);
        }
        finally
        {
            await using var cleanup = _testDatabase.CreateDbContext();
            await RemoveMeetingDetailsUniqueViolationTriggerAsync(cleanup);
        }

        await using var verify = _testDatabase.CreateDbContext();
        Assert.Equal(
            0,
            await verify.MeetingDetails.CountAsync(
                row => row.CalendarEntryId == entryId,
                TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Shared_audit_writer_enforces_meeting_details_create_update_deny_contracts()
    {
        await using var database = _testDatabase.CreateDbContext();
        var actor = await SeedEmployeeAsync(database, "MD Audit Writer");
        var writer = new SharedAuditEventWriter(database);
        var resourceId = Guid.NewGuid();
        var detailsId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        var cancellationToken = TestContext.Current.CancellationToken;

        using var createdAfter = MeetingDetailsAuditSnapshots.BuildStateMetadata(
            resourceId,
            detailsId,
            "DepartmentMeeting",
            true,
            false,
            0,
            0,
            0,
            actor.Id);
        using var createdWithChangedFields = MeetingDetailsAuditSnapshots.BuildStateMetadata(
            resourceId,
            detailsId,
            "DepartmentMeeting",
            true,
            false,
            0,
            0,
            0,
            actor.Id,
            ["summary"]);

        await Assert.ThrowsAsync<ArgumentException>(() => writer.AppendAsync(
            new SharedAuditEventAppendRequest(
                Guid.NewGuid(),
                actor.Id,
                MeetingDetailsAuditCodes.ModuleCode,
                MeetingDetailsAuditCodes.MeetingDetailsCreated,
                MeetingDetailsAuditCodes.ResourceType,
                resourceId,
                SharedAuditOutcomes.Succeeded,
                BeforeSnapshot: null,
                createdWithChangedFields,
                MeetingDetailsAuditCodes.SnapshotSchemaVersion,
                now),
            cancellationToken));

        await writer.AppendAsync(
            new SharedAuditEventAppendRequest(
                Guid.NewGuid(),
                actor.Id,
                MeetingDetailsAuditCodes.ModuleCode,
                MeetingDetailsAuditCodes.MeetingDetailsCreated,
                MeetingDetailsAuditCodes.ResourceType,
                resourceId,
                SharedAuditOutcomes.Succeeded,
                BeforeSnapshot: null,
                createdAfter,
                MeetingDetailsAuditCodes.SnapshotSchemaVersion,
                now),
            cancellationToken);

        using var before = MeetingDetailsAuditSnapshots.BuildStateMetadata(
            resourceId,
            detailsId,
            "DepartmentMeeting",
            true,
            false,
            0,
            0,
            0,
            actor.Id);
        using var afterUnsorted = JsonDocument.Parse(
            $$"""
            {
              "calendar_entry_id":"{{resourceId}}",
              "meeting_details_id":"{{detailsId}}",
              "entry_type":"DepartmentMeeting",
              "has_summary":true,
              "has_additional_notes":false,
              "discussion_point_count":0,
              "decision_count":0,
              "action_item_count":0,
              "recorded_by_employee_id":"{{actor.Id}}",
              "changed_fields":["summary","additional_notes"]
            }
            """);
        await Assert.ThrowsAsync<ArgumentException>(() => writer.AppendAsync(
            new SharedAuditEventAppendRequest(
                Guid.NewGuid(),
                actor.Id,
                MeetingDetailsAuditCodes.ModuleCode,
                MeetingDetailsAuditCodes.MeetingDetailsUpdated,
                MeetingDetailsAuditCodes.ResourceType,
                resourceId,
                SharedAuditOutcomes.Succeeded,
                before,
                afterUnsorted,
                MeetingDetailsAuditCodes.SnapshotSchemaVersion,
                now),
            cancellationToken));

        using var afterEmptyChanged = JsonDocument.Parse(
            $$"""
            {
              "calendar_entry_id":"{{resourceId}}",
              "meeting_details_id":"{{detailsId}}",
              "entry_type":"DepartmentMeeting",
              "has_summary":true,
              "has_additional_notes":false,
              "discussion_point_count":0,
              "decision_count":0,
              "action_item_count":0,
              "recorded_by_employee_id":"{{actor.Id}}",
              "changed_fields":[]
            }
            """);
        await Assert.ThrowsAsync<ArgumentException>(() => writer.AppendAsync(
            new SharedAuditEventAppendRequest(
                Guid.NewGuid(),
                actor.Id,
                MeetingDetailsAuditCodes.ModuleCode,
                MeetingDetailsAuditCodes.MeetingDetailsUpdated,
                MeetingDetailsAuditCodes.ResourceType,
                resourceId,
                SharedAuditOutcomes.Succeeded,
                before,
                afterEmptyChanged,
                MeetingDetailsAuditCodes.SnapshotSchemaVersion,
                now),
            cancellationToken));

        using var afterValid = MeetingDetailsAuditSnapshots.BuildStateMetadata(
            resourceId,
            detailsId,
            "DepartmentMeeting",
            true,
            true,
            0,
            0,
            0,
            actor.Id,
            ["additional_notes"]);
        await writer.AppendAsync(
            new SharedAuditEventAppendRequest(
                Guid.NewGuid(),
                actor.Id,
                MeetingDetailsAuditCodes.ModuleCode,
                MeetingDetailsAuditCodes.MeetingDetailsUpdated,
                MeetingDetailsAuditCodes.ResourceType,
                resourceId,
                SharedAuditOutcomes.Succeeded,
                before,
                afterValid,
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
        Assert.Equal(3, await database.SharedAuditEvents.CountAsync(cancellationToken));
    }

    [Fact]
    public async Task Check_constraints_uniqueness_hard_delete_fks_and_upgrade_inventory()
    {
        await using var database = _testDatabase.CreateDbContext();
        var ceo = await SeedEmployeeAsync(database, "MD Constraint CEO", roleId: FoundationReferenceData.Roles.CeoId);
        var entry = NewDepartmentMeeting(ceo.Id);
        database.CalendarEntries.Add(entry);
        var createdAt = DateTimeOffset.UtcNow;
        var details = new MeetingDetailsAggregate(
            Guid.NewGuid(),
            entry.Id,
            "Summary",
            null,
            ceo.Id,
            createdAt,
            createdAt,
            Guid.NewGuid());
        database.MeetingDetails.Add(details);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        database.ChangeTracker.Clear();

        await Assert.ThrowsAsync<DbUpdateException>(async () =>
        {
            database.MeetingDetails.Add(new MeetingDetailsAggregate(
                Guid.NewGuid(),
                entry.Id,
                "Duplicate",
                null,
                ceo.Id,
                createdAt,
                createdAt,
                Guid.NewGuid()));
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
                "Bad chronology",
                null,
                ceo.Id,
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
                  (id, calendar_entry_id, summary, additional_notes, recorded_by_employee_id, created_at, updated_at, row_version)
                VALUES
                  (@id, @entry_id, 'Bad chronology sql', NULL, @employee_id, @created_at, @updated_at, @row_version);
                """;
            AddGuid(badChronology, "id", Guid.NewGuid());
            AddGuid(badChronology, "entry_id", chronologyEntry.Id);
            AddGuid(badChronology, "employee_id", ceo.Id);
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
                  (id, calendar_entry_id, summary, additional_notes, recorded_by_employee_id, created_at, updated_at, row_version)
                VALUES
                  (@id, @entry_id, 'Null updated', NULL, @employee_id, @created_at, NULL, @row_version);
                """;
            AddGuid(nullUpdated, "id", Guid.NewGuid());
            AddGuid(nullUpdated, "entry_id", chronologyEntry.Id);
            AddGuid(nullUpdated, "employee_id", ceo.Id);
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
                    "fk_meeting_action_items_meeting_details",
                    "fk_meeting_action_items_owner_employee",
                    "fk_meeting_decisions_meeting_details",
                    "fk_meeting_details_calendar_entry",
                    "fk_meeting_details_recorded_by_employee",
                    "fk_meeting_discussion_points_meeting_details",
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
            "20260909194410_AddCalendarEntries",
            TestContext.Current.CancellationToken);
        await using (var before = upgradeDatabase.CreateDbContext())
        {
            var appliedBefore = await before.Database.GetAppliedMigrationsAsync(TestContext.Current.CancellationToken);
            MigrationHistoryAssert.AppliedThrough(before, appliedBefore, "20260909194410_AddCalendarEntries");
            Assert.False(await TableExistsAsync(before, "meeting_details"));
        }

        await upgradeDatabase.MigrateToAsync(targetMigration: null, TestContext.Current.CancellationToken);
        await using (var after = upgradeDatabase.CreateDbContext())
        {
            var appliedAfter = await after.Database.GetAppliedMigrationsAsync(TestContext.Current.CancellationToken);
            MigrationHistoryAssert.AppliedThrough(after, appliedAfter);
            Assert.Contains(appliedAfter, id => id.Contains("AddMeetingDetails", StringComparison.Ordinal));
            Assert.True(await TableExistsAsync(after, "meeting_details"));
            Assert.True(await TableExistsAsync(after, "meeting_discussion_points"));
            Assert.True(await TableExistsAsync(after, "meeting_decisions"));
            Assert.True(await TableExistsAsync(after, "meeting_action_items"));
        }
    }

    [Fact]
    public async Task Audit_failure_rolls_back_meeting_details_create()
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
            var identity = new FixedIdentityAccessor(ceo.Id.ToString("N"));
            var resolver = new FixedEmployeeResolver(
                ActiveContext(ceo.Id, new ActiveRoleGrant(MeetingDetailsAuthorization.CeoRoleCode, null)));
            var commands = new DatabaseMeetingDetailsCommandService(
                mutate,
                resolver,
                identity,
                new DatabaseCalendarMeetingDetailsParentAccess(mutate),
                new SharedAuditEventWriter(mutate),
                TimeProvider.System);

            var gate = await commands.BeginMutationAsync(ceo.Id, entry.Id, TestContext.Current.CancellationToken);
            var proceed = Assert.IsType<MeetingDetailsMutationGateResult.Proceed>(gate);
            var exception = await Assert.ThrowsAnyAsync<Exception>(() =>
                commands.CreateAfterGateAsync(
                    ceo.Id,
                    proceed.Parent,
                    new MeetingDetailsCreateDocument("Should roll back", null, null, null, null),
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
                    item.ActionCode == MeetingDetailsAuditCodes.MeetingDetailsCreated,
                TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Audit_failure_rolls_back_meeting_details_update_soft_replace()
    {
        Guid ceoId;
        Guid entryId;
        Guid detailsId;
        Guid rowVersion;
        await using (var setup = _testDatabase.CreateDbContext())
        {
            var ceo = await SeedEmployeeAsync(setup, "MD Audit Fail PATCH CEO", roleId: FoundationReferenceData.Roles.CeoId);
            ceoId = ceo.Id;
            var entry = NewDepartmentMeeting(ceo.Id);
            entryId = entry.Id;
            setup.CalendarEntries.Add(entry);
            var details = new MeetingDetailsAggregate(
                Guid.NewGuid(),
                entry.Id,
                "Original summary",
                null,
                ceo.Id,
                DateTimeOffset.UtcNow,
                DateTimeOffset.UtcNow,
                Guid.NewGuid());
            detailsId = details.Id;
            setup.MeetingDetails.Add(details);
            setup.MeetingDiscussionPoints.AddRange(
                new MeetingDiscussionPoint(Guid.NewGuid(), details.Id, "Old A", 0, DateTimeOffset.UtcNow),
                new MeetingDiscussionPoint(Guid.NewGuid(), details.Id, "Old B", 1, DateTimeOffset.UtcNow));
            await setup.SaveChangesAsync(TestContext.Current.CancellationToken);
            rowVersion = details.RowVersion;

            await InstallAuditInsertFailureTriggerAsync(setup);
        }

        try
        {
            await using var mutate = _testDatabase.CreateDbContext(new MeetingDetailsForUpdateCommandInterceptor());
            var commands = CreateCommands(mutate, ceoId);
            var gate = await commands.BeginMutationAsync(ceoId, entryId, TestContext.Current.CancellationToken);
            var proceed = Assert.IsType<MeetingDetailsMutationGateResult.Proceed>(gate);
            var exception = await Assert.ThrowsAnyAsync<Exception>(() =>
                commands.UpdateAfterGateAsync(
                    ceoId,
                    proceed.Parent,
                    new MeetingDetailsPatchDocument(
                        rowVersion,
                        SummarySpecified: true,
                        Summary: "Should roll back",
                        AdditionalNotesSpecified: false,
                        AdditionalNotes: null,
                        DiscussionPointsSpecified: true,
                        DiscussionPoints:
                        [
                            new MeetingDetailsDiscussionPointInput("New A"),
                            new MeetingDetailsDiscussionPointInput("New B"),
                        ],
                        DecisionsSpecified: false,
                        Decisions: null,
                        ActionItemsSpecified: false,
                        ActionItems: null),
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
            var stored = await verify.MeetingDetails.AsNoTracking().SingleAsync(
                row => row.CalendarEntryId == entryId,
                TestContext.Current.CancellationToken);
            Assert.Equal("Original summary", stored.Summary);
            Assert.Equal(rowVersion, stored.RowVersion);

            var active = await verify.MeetingDiscussionPoints
                .AsNoTracking()
                .Where(row => row.MeetingDetailsId == detailsId && row.RemovedAt == null)
                .OrderBy(row => row.DisplayOrder)
                .Select(row => row.Content)
                .ToListAsync(TestContext.Current.CancellationToken);
            Assert.Equal(["Old A", "Old B"], active);
            Assert.Equal(
                0,
                await verify.MeetingDiscussionPoints.CountAsync(
                    row => row.MeetingDetailsId == detailsId && row.RemovedAt != null,
                    TestContext.Current.CancellationToken));
            Assert.Equal(
                0,
                await verify.SharedAuditEvents.CountAsync(
                    item =>
                        item.ResourceId == entryId &&
                        item.ActionCode == MeetingDetailsAuditCodes.MeetingDetailsUpdated,
                    TestContext.Current.CancellationToken));
        }

        await using var recover = _testDatabase.CreateDbContext(new MeetingDetailsForUpdateCommandInterceptor());
        var recoverCommands = CreateCommands(recover, ceoId);
        var recoverGate = Assert.IsType<MeetingDetailsMutationGateResult.Proceed>(
            await recoverCommands.BeginMutationAsync(ceoId, entryId, TestContext.Current.CancellationToken));
        var recoverResult = await recoverCommands.UpdateAfterGateAsync(
            ceoId,
            recoverGate.Parent,
            new MeetingDetailsPatchDocument(
                rowVersion,
                SummarySpecified: true,
                Summary: "Recovered summary",
                AdditionalNotesSpecified: false,
                AdditionalNotes: null,
                DiscussionPointsSpecified: true,
                DiscussionPoints:
                [
                    new MeetingDetailsDiscussionPointInput("New A"),
                    new MeetingDetailsDiscussionPointInput("New B"),
                ],
                DecisionsSpecified: false,
                Decisions: null,
                ActionItemsSpecified: false,
                ActionItems: null),
            TestContext.Current.CancellationToken);
        Assert.IsType<MeetingDetailsUpdateResult.Success>(recoverResult);

        await using var after = _testDatabase.CreateDbContext();
        var recovered = await after.MeetingDetails.AsNoTracking().SingleAsync(
            row => row.CalendarEntryId == entryId,
            TestContext.Current.CancellationToken);
        Assert.Equal("Recovered summary", recovered.Summary);
        Assert.Equal(
            1,
            await after.SharedAuditEvents.CountAsync(
                item =>
                    item.ResourceId == entryId &&
                    item.ActionCode == MeetingDetailsAuditCodes.MeetingDetailsUpdated,
                TestContext.Current.CancellationToken));
    }

    private static DatabaseMeetingDetailsCommandService CreateCommands(InternalSystemDbContext database, Guid ceoId) =>
        new(
            database,
            new FixedEmployeeResolver(
                ActiveContext(ceoId, new ActiveRoleGrant(MeetingDetailsAuthorization.CeoRoleCode, null))),
            new FixedIdentityAccessor(ceoId.ToString("N")),
            new DatabaseCalendarMeetingDetailsParentAccess(database),
            new SharedAuditEventWriter(database),
            TimeProvider.System);

    private static async Task InstallDiscussionStatementOrderInstrumentationAsync(InternalSystemDbContext database) =>
        await ExecuteSqlAsync(
            database,
            """
            CREATE TABLE IF NOT EXISTS internal.test_md_discussion_stmt_log (
              id bigserial PRIMARY KEY,
              op text NOT NULL,
              recorded_at timestamptz NOT NULL DEFAULT clock_timestamp()
            );
            TRUNCATE internal.test_md_discussion_stmt_log;

            CREATE OR REPLACE FUNCTION internal.test_md_log_discussion_update()
            RETURNS trigger
            LANGUAGE plpgsql
            AS $$
            BEGIN
              IF NEW.removed_at IS NOT NULL AND OLD.removed_at IS NULL THEN
                INSERT INTO internal.test_md_discussion_stmt_log(op) VALUES ('soft_remove_update');
              END IF;
              RETURN NEW;
            END;
            $$;

            CREATE OR REPLACE FUNCTION internal.test_md_log_discussion_insert()
            RETURNS trigger
            LANGUAGE plpgsql
            AS $$
            BEGIN
              INSERT INTO internal.test_md_discussion_stmt_log(op) VALUES ('replacement_insert');
              RETURN NEW;
            END;
            $$;

            DROP TRIGGER IF EXISTS trg_test_md_log_discussion_update ON internal.meeting_discussion_points;
            CREATE TRIGGER trg_test_md_log_discussion_update
            BEFORE UPDATE ON internal.meeting_discussion_points
            FOR EACH ROW
            EXECUTE FUNCTION internal.test_md_log_discussion_update();

            DROP TRIGGER IF EXISTS trg_test_md_log_discussion_insert ON internal.meeting_discussion_points;
            CREATE TRIGGER trg_test_md_log_discussion_insert
            BEFORE INSERT ON internal.meeting_discussion_points
            FOR EACH ROW
            EXECUTE FUNCTION internal.test_md_log_discussion_insert();
            """);

    private static async Task RemoveDiscussionStatementOrderInstrumentationAsync(InternalSystemDbContext database) =>
        await ExecuteSqlAsync(
            database,
            """
            DROP TRIGGER IF EXISTS trg_test_md_log_discussion_update ON internal.meeting_discussion_points;
            DROP TRIGGER IF EXISTS trg_test_md_log_discussion_insert ON internal.meeting_discussion_points;
            DROP FUNCTION IF EXISTS internal.test_md_log_discussion_update();
            DROP FUNCTION IF EXISTS internal.test_md_log_discussion_insert();
            DROP TABLE IF EXISTS internal.test_md_discussion_stmt_log;
            """);

    private static async Task InstallMeetingDetailsUniqueViolationTriggerAsync(
        InternalSystemDbContext database,
        string constraintName,
        string sqlState) =>
        await ExecuteSqlAsync(
            database,
            $"""
            CREATE OR REPLACE FUNCTION internal.test_fail_meeting_details_insert()
            RETURNS trigger
            LANGUAGE plpgsql
            AS $$
            BEGIN
              RAISE SQLSTATE '{sqlState}'
                USING MESSAGE = 'test_fail_meeting_details_insert',
                      CONSTRAINT = '{constraintName}';
            END;
            $$;

            DROP TRIGGER IF EXISTS trg_test_fail_meeting_details_insert ON internal.meeting_details;
            CREATE TRIGGER trg_test_fail_meeting_details_insert
            BEFORE INSERT ON internal.meeting_details
            FOR EACH ROW
            EXECUTE FUNCTION internal.test_fail_meeting_details_insert();
            """);

    private static async Task RemoveMeetingDetailsUniqueViolationTriggerAsync(InternalSystemDbContext database) =>
        await ExecuteSqlAsync(
            database,
            """
            DROP TRIGGER IF EXISTS trg_test_fail_meeting_details_insert ON internal.meeting_details;
            DROP FUNCTION IF EXISTS internal.test_fail_meeting_details_insert();
            """);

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

    private sealed class SaveChangesCountInterceptor : ISaveChangesInterceptor
    {
        public int Count { get; private set; }

        public void Reset() => Count = 0;

        public InterceptionResult<int> SavingChanges(
            DbContextEventData eventData,
            InterceptionResult<int> result)
        {
            Count++;
            return result;
        }

        public ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            Count++;
            return ValueTask.FromResult(result);
        }
    }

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
