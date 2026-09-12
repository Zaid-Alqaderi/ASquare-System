using System.Collections.Immutable;
using System.Data;
using System.Data.Common;
using System.Globalization;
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
public sealed class MeetingDetailsConcurrencyProofTests(PostgreSqlFixture fixture) : IAsyncLifetime
{
    private PostgreSqlTestDatabase _testDatabase = null!;

    public async ValueTask InitializeAsync() =>
        _testDatabase = await fixture.CreateTestDatabaseAsync(TestContext.Current.CancellationToken);

    public ValueTask DisposeAsync() =>
        _testDatabase is null ? ValueTask.CompletedTask : _testDatabase.DisposeAsync();

    [Fact]
    public async Task Calendar_cancel_holds_row_then_meeting_details_mutation_gets_not_scheduled()
    {
        Guid ceoId;
        Guid entryId;
        Guid detailsRowVersion;
        await using (var setup = _testDatabase.CreateDbContext(new MeetingDetailsForUpdateCommandInterceptor()))
        {
            var ceo = await SeedEmployeeAsync(setup, "MD Cancel-first CEO", roleId: FoundationReferenceData.Roles.CeoId);
            ceoId = ceo.Id;
            var entry = NewDepartmentMeeting(ceo.Id);
            entryId = entry.Id;
            setup.CalendarEntries.Add(entry);
            var details = NewDetails(entry.Id, ceo.Id, "Original");
            setup.MeetingDetails.Add(details);
            await setup.SaveChangesAsync(TestContext.Current.CancellationToken);
            detailsRowVersion = details.RowVersion;
        }

        await using var calendarDb = _testDatabase.CreateDbContext();
        await using var calendarTx = await calendarDb.Database.BeginTransactionAsync(TestContext.Current.CancellationToken);
        var calendarCommands = new DatabaseCalendarCommandService(
            calendarDb,
            new SharedAuditEventWriter(calendarDb),
            TimeProvider.System);
        var calendarEntry = await calendarDb.CalendarEntries.SingleAsync(
            row => row.Id == entryId,
            TestContext.Current.CancellationToken);
        var cancelResult = await calendarCommands.CancelAsync(
            ceoId,
            entryId,
            calendarEntry.RowVersion,
            TestContext.Current.CancellationToken);
        Assert.IsType<CalendarLifecycleResult.Success>(cancelResult);
        var holderPid = await GetBackendPidAsync(calendarDb, TestContext.Current.CancellationToken);

        await using var mdDb = _testDatabase.CreateDbContext(new MeetingDetailsForUpdateCommandInterceptor());
        await mdDb.Database.OpenConnectionAsync(TestContext.Current.CancellationToken);
        var waiterPid = await GetBackendPidAsync(mdDb, TestContext.Current.CancellationToken);
        var mdCommands = CreateCommands(mdDb, ceoId);
        var mdTask = MutateSummaryOrReturnGateAsync(
            mdCommands,
            ceoId,
            entryId,
            detailsRowVersion,
            "Should not apply",
            TestContext.Current.CancellationToken);

        await WaitUntilBlockedByHolderAsync(
            _testDatabase.ConnectionString,
            waiterPid,
            holderPid,
            TestContext.Current.CancellationToken);

        await calendarTx.CommitAsync(TestContext.Current.CancellationToken);
        var mdResult = await mdTask;
        Assert.IsType<MeetingDetailsMutationGateResult.NotScheduled>(mdResult);

        await using var verify = _testDatabase.CreateDbContext();
        var stored = await verify.MeetingDetails.AsNoTracking().SingleAsync(
            row => row.CalendarEntryId == entryId,
            TestContext.Current.CancellationToken);
        Assert.Equal("Original", stored.Summary);
        Assert.Equal(detailsRowVersion, stored.RowVersion);
        Assert.Equal(
            0,
            await verify.SharedAuditEvents.CountAsync(
                item =>
                    item.ResourceId == entryId &&
                    item.ActionCode == MeetingDetailsAuditCodes.MeetingDetailsUpdated,
                TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Meeting_details_parent_lock_blocks_calendar_cancel_until_commit()
    {
        Guid ceoId;
        Guid entryId;
        Guid detailsRowVersion;
        Guid calendarRowVersion;
        await using (var setup = _testDatabase.CreateDbContext(new MeetingDetailsForUpdateCommandInterceptor()))
        {
            var ceo = await SeedEmployeeAsync(setup, "MD Details-first CEO", roleId: FoundationReferenceData.Roles.CeoId);
            ceoId = ceo.Id;
            var entry = NewDepartmentMeeting(ceo.Id);
            entryId = entry.Id;
            setup.CalendarEntries.Add(entry);
            var details = NewDetails(entry.Id, ceo.Id, "Original");
            setup.MeetingDetails.Add(details);
            await setup.SaveChangesAsync(TestContext.Current.CancellationToken);
            calendarRowVersion = entry.RowVersion;
            detailsRowVersion = details.RowVersion;
        }

        await using var mdDb = _testDatabase.CreateDbContext(new MeetingDetailsForUpdateCommandInterceptor());
        var mdCommands = CreateCommands(mdDb, ceoId);
        var gate = Assert.IsType<MeetingDetailsMutationGateResult.Proceed>(
            await mdCommands.BeginMutationAsync(ceoId, entryId, TestContext.Current.CancellationToken));
        var holderPid = await GetBackendPidAsync(mdDb, TestContext.Current.CancellationToken);

        await using var calendarDb = _testDatabase.CreateDbContext();
        await calendarDb.Database.OpenConnectionAsync(TestContext.Current.CancellationToken);
        var waiterPid = await GetBackendPidAsync(calendarDb, TestContext.Current.CancellationToken);
        var calendarCommands = new DatabaseCalendarCommandService(
            calendarDb,
            new SharedAuditEventWriter(calendarDb),
            TimeProvider.System);
        var cancelTask = calendarCommands.CancelAsync(
            ceoId,
            entryId,
            calendarRowVersion,
            TestContext.Current.CancellationToken);

        await WaitUntilBlockedByHolderAsync(
            _testDatabase.ConnectionString,
            waiterPid,
            holderPid,
            TestContext.Current.CancellationToken);

        var updateResult = await mdCommands.UpdateAfterGateAsync(
            ceoId,
            gate.Parent,
            SummaryPatch(detailsRowVersion, "Updated under parent lock"),
            TestContext.Current.CancellationToken);
        Assert.IsType<MeetingDetailsUpdateResult.Success>(updateResult);

        var cancelResult = await cancelTask;
        Assert.IsType<CalendarLifecycleResult.Success>(cancelResult);

        await using var verify = _testDatabase.CreateDbContext();
        var stored = await verify.MeetingDetails.AsNoTracking().SingleAsync(
            row => row.CalendarEntryId == entryId,
            TestContext.Current.CancellationToken);
        Assert.Equal("Updated under parent lock", stored.Summary);
        Assert.Equal(
            1,
            await verify.SharedAuditEvents.CountAsync(
                item =>
                    item.ResourceId == entryId &&
                    item.ActionCode == MeetingDetailsAuditCodes.MeetingDetailsUpdated,
                TestContext.Current.CancellationToken));
        var calendar = await verify.CalendarEntries.AsNoTracking().SingleAsync(
            row => row.Id == entryId,
            TestContext.Current.CancellationToken);
        Assert.Equal(CalendarEntryStatuses.Cancelled, calendar.Status);
    }

    [Fact]
    public async Task Concurrent_editors_second_waits_then_concurrency_conflict()
    {
        Guid ceoId;
        Guid entryId;
        Guid rowVersion;
        await using (var setup = _testDatabase.CreateDbContext(new MeetingDetailsForUpdateCommandInterceptor()))
        {
            var ceo = await SeedEmployeeAsync(setup, "MD Race Editors CEO", roleId: FoundationReferenceData.Roles.CeoId);
            ceoId = ceo.Id;
            var entry = NewDepartmentMeeting(ceo.Id);
            entryId = entry.Id;
            setup.CalendarEntries.Add(entry);
            var details = NewDetails(entry.Id, ceo.Id, "Original");
            setup.MeetingDetails.Add(details);
            await setup.SaveChangesAsync(TestContext.Current.CancellationToken);
            rowVersion = details.RowVersion;
        }

        await using var firstContext = _testDatabase.CreateDbContext(new MeetingDetailsForUpdateCommandInterceptor());
        await using var secondContext = _testDatabase.CreateDbContext(new MeetingDetailsForUpdateCommandInterceptor());
        var first = CreateCommands(firstContext, ceoId);
        var second = CreateCommands(secondContext, ceoId);

        var firstGate = Assert.IsType<MeetingDetailsMutationGateResult.Proceed>(
            await first.BeginMutationAsync(ceoId, entryId, TestContext.Current.CancellationToken));
        var holderPid = await GetBackendPidAsync(firstContext, TestContext.Current.CancellationToken);

        await secondContext.Database.OpenConnectionAsync(TestContext.Current.CancellationToken);
        var waiterPid = await GetBackendPidAsync(secondContext, TestContext.Current.CancellationToken);
        var secondGateTask = second.BeginMutationAsync(ceoId, entryId, TestContext.Current.CancellationToken);

        await WaitUntilBlockedByHolderAsync(
            _testDatabase.ConnectionString,
            waiterPid,
            holderPid,
            TestContext.Current.CancellationToken);

        var firstResult = await first.UpdateAfterGateAsync(
            ceoId,
            firstGate.Parent,
            SummaryPatch(rowVersion, "First writer"),
            TestContext.Current.CancellationToken);
        Assert.IsType<MeetingDetailsUpdateResult.Success>(firstResult);

        var secondGate = Assert.IsType<MeetingDetailsMutationGateResult.Proceed>(await secondGateTask);
        var secondResult = await second.UpdateAfterGateAsync(
            ceoId,
            secondGate.Parent,
            SummaryPatch(rowVersion, "Second writer"),
            TestContext.Current.CancellationToken);
        Assert.IsType<MeetingDetailsUpdateResult.ConcurrencyConflict>(secondResult);

        await using var verify = _testDatabase.CreateDbContext();
        var stored = await verify.MeetingDetails.AsNoTracking().SingleAsync(
            row => row.CalendarEntryId == entryId,
            TestContext.Current.CancellationToken);
        Assert.Equal("First writer", stored.Summary);
        Assert.Equal(
            1,
            await verify.SharedAuditEvents.CountAsync(
                item =>
                    item.ResourceId == entryId &&
                    item.ActionCode == MeetingDetailsAuditCodes.MeetingDetailsUpdated,
                TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Parent_then_details_lock_order_stress_without_deadlock()
    {
        Guid ceoId;
        await using (var setup = _testDatabase.CreateDbContext(new MeetingDetailsForUpdateCommandInterceptor()))
        {
            var ceo = await SeedEmployeeAsync(setup, "MD Lock-stress CEO", roleId: FoundationReferenceData.Roles.CeoId);
            ceoId = ceo.Id;
        }

        for (var iteration = 0; iteration < 10; iteration++)
        {
            using var iterationCts = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
            iterationCts.CancelAfter(TimeSpan.FromSeconds(15));
            var ct = iterationCts.Token;

            Guid entryForCancelFirst;
            Guid detailsRvCancelFirst;
            Guid entryForDetailsFirst;
            Guid detailsRvDetailsFirst;
            Guid calendarRvDetailsFirst;
            await using (var seed = _testDatabase.CreateDbContext(new MeetingDetailsForUpdateCommandInterceptor()))
            {
                var cancelFirst = NewDepartmentMeeting(ceoId);
                entryForCancelFirst = cancelFirst.Id;
                seed.CalendarEntries.Add(cancelFirst);
                var cancelFirstDetails = NewDetails(cancelFirst.Id, ceoId, "Cancel-first");
                seed.MeetingDetails.Add(cancelFirstDetails);

                var detailsFirst = NewDepartmentMeeting(ceoId);
                entryForDetailsFirst = detailsFirst.Id;
                seed.CalendarEntries.Add(detailsFirst);
                var detailsFirstAggregate = NewDetails(detailsFirst.Id, ceoId, "Details-first");
                seed.MeetingDetails.Add(detailsFirstAggregate);

                await seed.SaveChangesAsync(ct);
                detailsRvCancelFirst = cancelFirstDetails.RowVersion;
                detailsRvDetailsFirst = detailsFirstAggregate.RowVersion;
                calendarRvDetailsFirst = detailsFirst.RowVersion;
            }

            var cancelFirstTask = RunCancelThenMdNotScheduledAsync(
                ceoId,
                entryForCancelFirst,
                detailsRvCancelFirst,
                ct);
            var detailsFirstTask = RunMdThenCancelAsync(
                ceoId,
                entryForDetailsFirst,
                detailsRvDetailsFirst,
                calendarRvDetailsFirst,
                ct);

            await Task.WhenAll(cancelFirstTask, detailsFirstTask).WaitAsync(ct);
        }
    }

    [Fact]
    public async Task Hidden_parent_lookup_does_not_hold_row_lock()
    {
        Guid outsiderId;
        Guid ceoId;
        Guid entryId;
        await using (var setup = _testDatabase.CreateDbContext(new MeetingDetailsForUpdateCommandInterceptor()))
        {
            var creator = await SeedEmployeeAsync(setup, "Hidden lock creator", committee: true);
            var outsider = await SeedEmployeeAsync(setup, "Hidden lock outsider");
            outsiderId = outsider.Id;
            var ceo = await SeedEmployeeAsync(setup, "Hidden lock CEO", roleId: FoundationReferenceData.Roles.CeoId);
            ceoId = ceo.Id;
            var entry = NewClientMeeting(creator.Id);
            entryId = entry.Id;
            setup.CalendarEntries.Add(entry);
            await setup.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        var capture = new SqlCaptureInterceptor();
        await using var outsiderDb = _testDatabase.CreateDbContext(
            new MeetingDetailsForUpdateCommandInterceptor(),
            capture);
        var outsiderAccess = new DatabaseCalendarMeetingDetailsParentAccess(outsiderDb);
        await using var outsiderTx = await outsiderDb.Database.BeginTransactionAsync(TestContext.Current.CancellationToken);
        capture.Commands.Clear();
        var hidden = await outsiderAccess.LockVisibleParentForMutationAsync(
            entryId,
            ActiveContext(outsiderId),
            TestContext.Current.CancellationToken);
        Assert.Null(hidden);

        var lockSql = Assert.Single(
            capture.Commands,
            sql => sql.Contains(MeetingDetailsForUpdateCommandInterceptor.ParentForUpdateTag, StringComparison.Ordinal));
        Assert.Contains("FOR UPDATE", lockSql, StringComparison.OrdinalIgnoreCase);
        var forUpdateIndex = lockSql.IndexOf("FOR UPDATE", StringComparison.OrdinalIgnoreCase);
        var visibilityIndex = lockSql.IndexOf("entry_type", StringComparison.OrdinalIgnoreCase);
        Assert.True(visibilityIndex >= 0, $"Expected visibility predicates in SQL: {lockSql}");
        Assert.True(visibilityIndex < forUpdateIndex, $"Expected visibility before FOR UPDATE: {lockSql}");

        await using (var probe = new NpgsqlConnection(_testDatabase.ConnectionString))
        {
            await probe.OpenAsync(TestContext.Current.CancellationToken);
            await using var setTimeout = new NpgsqlCommand("SET lock_timeout = '1s'", probe);
            await setTimeout.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
            await using var selectForUpdate = new NpgsqlCommand(
                "SELECT id FROM internal.calendar_entries WHERE id = @id FOR UPDATE",
                probe);
            selectForUpdate.Parameters.AddWithValue("id", entryId);
            var started = DateTime.UtcNow;
            var lockedId = await selectForUpdate.ExecuteScalarAsync(TestContext.Current.CancellationToken);
            Assert.Equal(entryId, lockedId);
            Assert.True(
                (DateTime.UtcNow - started) < TimeSpan.FromSeconds(1),
                "Hidden parent miss must not hold a row lock that blocks FOR UPDATE.");
        }

        await outsiderTx.RollbackAsync(TestContext.Current.CancellationToken);

        await using var ceoDb = _testDatabase.CreateDbContext(new MeetingDetailsForUpdateCommandInterceptor());
        var ceoCommands = CreateCommands(ceoDb, ceoId);
        _ = Assert.IsType<MeetingDetailsMutationGateResult.Proceed>(
            await ceoCommands.BeginMutationAsync(ceoId, entryId, TestContext.Current.CancellationToken));
        var holderPid = await GetBackendPidAsync(ceoDb, TestContext.Current.CancellationToken);

        await using var blocked = new NpgsqlConnection(_testDatabase.ConnectionString);
        await blocked.OpenAsync(TestContext.Current.CancellationToken);
        var waiterPid = await GetBackendPidAsync(blocked, TestContext.Current.CancellationToken);
        await using var blockedTimeout = new NpgsqlCommand("SET lock_timeout = '15s'", blocked);
        await blockedTimeout.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
        await using var blockedSelect = new NpgsqlCommand(
            "SELECT id FROM internal.calendar_entries WHERE id = @id FOR UPDATE",
            blocked);
        blockedSelect.Parameters.AddWithValue("id", entryId);
        var blockedTask = blockedSelect.ExecuteScalarAsync(TestContext.Current.CancellationToken);

        await WaitUntilBlockedByHolderAsync(
            _testDatabase.ConnectionString,
            waiterPid,
            holderPid,
            TestContext.Current.CancellationToken);

        await ceoCommands.AbortMutationAsync(TestContext.Current.CancellationToken);
        var acquired = await blockedTask;
        Assert.Equal(entryId, acquired);
    }

    [Fact]
    public async Task Concurrent_duplicate_create_one_wins_other_conflict()
    {
        Guid ceoId;
        Guid entryId;
        await using (var setup = _testDatabase.CreateDbContext(new MeetingDetailsForUpdateCommandInterceptor()))
        {
            var ceo = await SeedEmployeeAsync(setup, "MD Dup-create CEO", roleId: FoundationReferenceData.Roles.CeoId);
            ceoId = ceo.Id;
            var entry = NewDepartmentMeeting(ceo.Id);
            entryId = entry.Id;
            setup.CalendarEntries.Add(entry);
            await setup.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var firstContext = _testDatabase.CreateDbContext(new MeetingDetailsForUpdateCommandInterceptor());
        await using var secondContext = _testDatabase.CreateDbContext(new MeetingDetailsForUpdateCommandInterceptor());
        var first = CreateCommands(firstContext, ceoId);
        var second = CreateCommands(secondContext, ceoId);

        var firstGate = Assert.IsType<MeetingDetailsMutationGateResult.Proceed>(
            await first.BeginMutationAsync(ceoId, entryId, TestContext.Current.CancellationToken));
        var holderPid = await GetBackendPidAsync(firstContext, TestContext.Current.CancellationToken);

        await secondContext.Database.OpenConnectionAsync(TestContext.Current.CancellationToken);
        var waiterPid = await GetBackendPidAsync(secondContext, TestContext.Current.CancellationToken);
        var secondGateTask = second.BeginMutationAsync(ceoId, entryId, TestContext.Current.CancellationToken);

        await WaitUntilBlockedByHolderAsync(
            _testDatabase.ConnectionString,
            waiterPid,
            holderPid,
            TestContext.Current.CancellationToken);

        var firstCreate = await first.CreateAfterGateAsync(
            ceoId,
            firstGate.Parent,
            new MeetingDetailsCreateDocument("First create", null, null, null, null),
            TestContext.Current.CancellationToken);
        Assert.IsType<MeetingDetailsCreateResult.Success>(firstCreate);

        var secondGate = Assert.IsType<MeetingDetailsMutationGateResult.Proceed>(await secondGateTask);
        var secondCreate = await second.CreateAfterGateAsync(
            ceoId,
            secondGate.Parent,
            new MeetingDetailsCreateDocument("Second create", null, null, null, null),
            TestContext.Current.CancellationToken);
        Assert.IsType<MeetingDetailsCreateResult.Conflict>(secondCreate);

        await using var verify = _testDatabase.CreateDbContext();
        Assert.Equal(
            1,
            await verify.MeetingDetails.CountAsync(
                row => row.CalendarEntryId == entryId,
                TestContext.Current.CancellationToken));
        var stored = await verify.MeetingDetails.AsNoTracking().SingleAsync(
            row => row.CalendarEntryId == entryId,
            TestContext.Current.CancellationToken);
        Assert.Equal("First create", stored.Summary);
        Assert.Equal(
            1,
            await verify.SharedAuditEvents.CountAsync(
                item =>
                    item.ResourceId == entryId &&
                    item.ActionCode == MeetingDetailsAuditCodes.MeetingDetailsCreated,
                TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Tagged_parent_lock_with_transaction_appends_for_update()
    {
        var capture = new SqlCaptureInterceptor();
        var forUpdate = new MeetingDetailsForUpdateCommandInterceptor();
        await using var database = _testDatabase.CreateDbContext(forUpdate, capture);
        var ceo = await SeedEmployeeAsync(database, "Interceptor CEO", roleId: FoundationReferenceData.Roles.CeoId);
        var entry = NewDepartmentMeeting(ceo.Id);
        database.CalendarEntries.Add(entry);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        database.ChangeTracker.Clear();

        var access = new DatabaseCalendarMeetingDetailsParentAccess(database);
        await using var tx = await database.Database.BeginTransactionAsync(TestContext.Current.CancellationToken);
        capture.Commands.Clear();
        var parent = await access.LockVisibleParentForMutationAsync(
            entry.Id,
            ActiveContext(ceo.Id, new ActiveRoleGrant(MeetingDetailsAuthorization.CeoRoleCode, null)),
            TestContext.Current.CancellationToken);
        Assert.NotNull(parent);

        var lockSql = Assert.Single(
            capture.Commands,
            sql => sql.Contains(MeetingDetailsForUpdateCommandInterceptor.ParentForUpdateTag, StringComparison.Ordinal));
        Assert.Contains("FOR UPDATE", lockSql, StringComparison.OrdinalIgnoreCase);
        await tx.RollbackAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Tagged_parent_lock_without_transaction_throws()
    {
        var forUpdate = new MeetingDetailsForUpdateCommandInterceptor();
        await using var database = _testDatabase.CreateDbContext(forUpdate);
        var ceo = await SeedEmployeeAsync(database, "Interceptor no-tx CEO", roleId: FoundationReferenceData.Roles.CeoId);
        var entry = NewDepartmentMeeting(ceo.Id);
        database.CalendarEntries.Add(entry);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        database.ChangeTracker.Clear();

        var access = new DatabaseCalendarMeetingDetailsParentAccess(database);
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            access.LockVisibleParentForMutationAsync(
                entry.Id,
                ActiveContext(ceo.Id, new ActiveRoleGrant(MeetingDetailsAuthorization.CeoRoleCode, null)),
                TestContext.Current.CancellationToken));
        Assert.Contains("ambient database transaction", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Untagged_select_does_not_append_for_update()
    {
        var capture = new SqlCaptureInterceptor();
        var forUpdate = new MeetingDetailsForUpdateCommandInterceptor();
        await using var database = _testDatabase.CreateDbContext(forUpdate, capture);
        var ceo = await SeedEmployeeAsync(database, "Interceptor untagged CEO", roleId: FoundationReferenceData.Roles.CeoId);
        var entry = NewDepartmentMeeting(ceo.Id);
        database.CalendarEntries.Add(entry);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        database.ChangeTracker.Clear();

        capture.Commands.Clear();
        _ = await database.CalendarEntries
            .AsNoTracking()
            .Where(row => row.Id == entry.Id)
            .Select(row => row.Id)
            .SingleAsync(TestContext.Current.CancellationToken);

        Assert.NotEmpty(capture.Commands);
        Assert.All(
            capture.Commands,
            sql => Assert.DoesNotContain("FOR UPDATE", sql, StringComparison.OrdinalIgnoreCase));
    }

    private async Task RunCancelThenMdNotScheduledAsync(
        Guid ceoId,
        Guid entryId,
        Guid detailsRowVersion,
        CancellationToken cancellationToken)
    {
        await using var calendarDb = _testDatabase.CreateDbContext();
        await using var calendarTx = await calendarDb.Database.BeginTransactionAsync(cancellationToken);
        var calendarCommands = new DatabaseCalendarCommandService(
            calendarDb,
            new SharedAuditEventWriter(calendarDb),
            TimeProvider.System);
        var calendarEntry = await calendarDb.CalendarEntries.SingleAsync(
            row => row.Id == entryId,
            cancellationToken);
        Assert.IsType<CalendarLifecycleResult.Success>(
            await calendarCommands.CancelAsync(ceoId, entryId, calendarEntry.RowVersion, cancellationToken));
        var holderPid = await GetBackendPidAsync(calendarDb, cancellationToken);

        await using var mdDb = _testDatabase.CreateDbContext(new MeetingDetailsForUpdateCommandInterceptor());
        await mdDb.Database.OpenConnectionAsync(cancellationToken);
        var waiterPid = await GetBackendPidAsync(mdDb, cancellationToken);
        var mdCommands = CreateCommands(mdDb, ceoId);
        var mdTask = MutateSummaryOrReturnGateAsync(
            mdCommands,
            ceoId,
            entryId,
            detailsRowVersion,
            "stress-cancel-first",
            cancellationToken);

        await WaitUntilBlockedByHolderAsync(
            _testDatabase.ConnectionString,
            waiterPid,
            holderPid,
            cancellationToken);

        await calendarTx.CommitAsync(cancellationToken);
        Assert.IsType<MeetingDetailsMutationGateResult.NotScheduled>(await mdTask);
    }

    private async Task RunMdThenCancelAsync(
        Guid ceoId,
        Guid entryId,
        Guid detailsRowVersion,
        Guid calendarRowVersion,
        CancellationToken cancellationToken)
    {
        await using var mdDb = _testDatabase.CreateDbContext(new MeetingDetailsForUpdateCommandInterceptor());
        var mdCommands = CreateCommands(mdDb, ceoId);
        var gate = Assert.IsType<MeetingDetailsMutationGateResult.Proceed>(
            await mdCommands.BeginMutationAsync(ceoId, entryId, cancellationToken));
        var holderPid = await GetBackendPidAsync(mdDb, cancellationToken);

        await using var calendarDb = _testDatabase.CreateDbContext();
        await calendarDb.Database.OpenConnectionAsync(cancellationToken);
        var waiterPid = await GetBackendPidAsync(calendarDb, cancellationToken);
        var calendarCommands = new DatabaseCalendarCommandService(
            calendarDb,
            new SharedAuditEventWriter(calendarDb),
            TimeProvider.System);
        var cancelTask = calendarCommands.CancelAsync(ceoId, entryId, calendarRowVersion, cancellationToken);

        await WaitUntilBlockedByHolderAsync(
            _testDatabase.ConnectionString,
            waiterPid,
            holderPid,
            cancellationToken);

        Assert.IsType<MeetingDetailsUpdateResult.Success>(
            await mdCommands.UpdateAfterGateAsync(
                ceoId,
                gate.Parent,
                SummaryPatch(detailsRowVersion, "stress-details-first"),
                cancellationToken));
        Assert.IsType<CalendarLifecycleResult.Success>(await cancelTask);
    }

    private static async Task<int> GetBackendPidAsync(DbContext database, CancellationToken cancellationToken)
    {
        var connection = database.Database.GetDbConnection();
        if (connection.State != ConnectionState.Open)
        {
            await database.Database.OpenConnectionAsync(cancellationToken);
        }

        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT pg_backend_pid()";
        if (database.Database.CurrentTransaction is { } currentTransaction)
        {
            command.Transaction = currentTransaction.GetDbTransaction();
        }

        var scalar = await command.ExecuteScalarAsync(cancellationToken);
        return Convert.ToInt32(scalar, CultureInfo.InvariantCulture);
    }

    private static async Task<int> GetBackendPidAsync(NpgsqlConnection connection, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand("SELECT pg_backend_pid()", connection);
        var scalar = await command.ExecuteScalarAsync(cancellationToken);
        return Convert.ToInt32(scalar, CultureInfo.InvariantCulture);
    }

    private static async Task WaitUntilBlockedByHolderAsync(
        string connectionString,
        int waiterPid,
        int holderPid,
        CancellationToken cancellationToken,
        TimeSpan? timeout = null)
    {
        var effectiveTimeout = timeout ?? TimeSpan.FromSeconds(10);
        await using var observer = new NpgsqlConnection(connectionString);
        await observer.OpenAsync(cancellationToken);

        string? lastState = null;
        string? lastWaitEventType = null;
        string? lastWaitEvent = null;
        string? lastBlockers = null;
        string? lastQuery = null;
        var deadline = DateTime.UtcNow + effectiveTimeout;

        while (DateTime.UtcNow < deadline)
        {
            cancellationToken.ThrowIfCancellationRequested();

            await using (var command = new NpgsqlCommand(
                             """
                             SELECT
                                 a.state,
                                 a.wait_event_type,
                                 a.wait_event,
                                 COALESCE(array_to_string(pg_blocking_pids(a.pid), ','), '') AS blockers,
                                 left(COALESCE(a.query, ''), 200) AS query_snippet
                             FROM pg_stat_activity AS a
                             WHERE a.pid = @waiter_pid
                             """,
                             observer))
            {
                command.Parameters.AddWithValue("waiter_pid", waiterPid);
                await using var reader = await command.ExecuteReaderAsync(cancellationToken);
                if (await reader.ReadAsync(cancellationToken))
                {
                    lastState = reader.IsDBNull(0) ? null : reader.GetString(0);
                    lastWaitEventType = reader.IsDBNull(1) ? null : reader.GetString(1);
                    lastWaitEvent = reader.IsDBNull(2) ? null : reader.GetString(2);
                    lastBlockers = reader.IsDBNull(3) ? string.Empty : reader.GetString(3);
                    lastQuery = reader.IsDBNull(4) ? null : reader.GetString(4);

                    var blockers = ParsePidList(lastBlockers);
                    if (string.Equals(lastWaitEventType, "Lock", StringComparison.Ordinal) &&
                        blockers.Contains(holderPid))
                    {
                        return;
                    }
                }
                else
                {
                    lastState = null;
                    lastWaitEventType = null;
                    lastWaitEvent = null;
                    lastBlockers = null;
                    lastQuery = null;
                }
            }

            await Task.Delay(TimeSpan.FromMilliseconds(25), cancellationToken);
        }

        Assert.Fail(
            $"Timed out waiting for pid {waiterPid} to be Lock-blocked by holder pid {holderPid}. " +
            $"state={lastState ?? "<missing>"}; wait_event_type={lastWaitEventType ?? "<null>"}; " +
            $"wait_event={lastWaitEvent ?? "<null>"}; blockers={lastBlockers ?? "<missing>"}; " +
            $"query={lastQuery ?? "<missing>"}");
    }

    private static HashSet<int> ParsePidList(string? csv)
    {
        var result = new HashSet<int>();
        if (string.IsNullOrWhiteSpace(csv))
        {
            return result;
        }

        foreach (var part in csv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (int.TryParse(part, NumberStyles.Integer, CultureInfo.InvariantCulture, out var pid))
            {
                result.Add(pid);
            }
        }

        return result;
    }

    private static async Task<object> MutateSummaryOrReturnGateAsync(
        DatabaseMeetingDetailsCommandService commands,
        Guid ceoId,
        Guid entryId,
        Guid detailsRowVersion,
        string summary,
        CancellationToken cancellationToken)
    {
        var gate = await commands.BeginMutationAsync(ceoId, entryId, cancellationToken);
        if (gate is not MeetingDetailsMutationGateResult.Proceed proceed)
        {
            return gate;
        }

        return await commands.UpdateAfterGateAsync(
            ceoId,
            proceed.Parent,
            SummaryPatch(detailsRowVersion, summary),
            cancellationToken);
    }

    private static MeetingDetailsPatchDocument SummaryPatch(Guid rowVersion, string summary) =>
        new(
            rowVersion,
            SummarySpecified: true,
            Summary: summary,
            AdditionalNotesSpecified: false,
            AdditionalNotes: null,
            DiscussionPointsSpecified: false,
            DiscussionPoints: null,
            DecisionsSpecified: false,
            Decisions: null,
            ActionItemsSpecified: false,
            ActionItems: null);

    private static MeetingDetailsAggregate NewDetails(Guid entryId, Guid recordedBy, string summary) =>
        new(
            Guid.NewGuid(),
            entryId,
            summary,
            null,
            recordedBy,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow,
            Guid.NewGuid());

    private static DatabaseMeetingDetailsCommandService CreateCommands(InternalSystemDbContext database, Guid ceoId) =>
        new(
            database,
            new FixedEmployeeResolver(
                ActiveContext(ceoId, new ActiveRoleGrant(MeetingDetailsAuthorization.CeoRoleCode, null))),
            new FixedIdentityAccessor(ceoId.ToString("N")),
            new DatabaseCalendarMeetingDetailsParentAccess(database),
            new SharedAuditEventWriter(database),
            TimeProvider.System);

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
