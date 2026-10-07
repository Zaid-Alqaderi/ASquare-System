using System.Data.Common;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Calendar.Application;
using A.Square.InternalSystem.Calendar.Domain;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;

namespace A.Square.InternalSystem.PostgreSqlIntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class CalendarProductionPathPersistenceTests(PostgreSqlFixture fixture) : IAsyncLifetime
{
    private const string IdentityProvider = "calendar-test-provider";
    private const string IdentityTenant = "calendar-test-tenant";

    private static readonly string[] RatifiedCalendarIndexNames =
    [
        "pk_calendar_entries",
        "pk_calendar_entry_participants",
        "pk_calendar_external_participants",
        "ix_calendar_entries_visibility_type_status",
        "ix_calendar_entries_all_day_range",
        "ix_calendar_entries_timed_range",
        "ix_calendar_entries_department_all_day",
        "ix_calendar_entries_department_timed",
        "ix_calendar_entries_project_scope",
        "ix_calendar_entries_creator_client",
        "ux_calendar_entry_participants_active_pair",
        "ix_calendar_external_participants_active",
    ];

    private PostgreSqlTestDatabase _testDatabase = null!;

    public async ValueTask InitializeAsync() =>
        _testDatabase = await fixture.CreateTestDatabaseAsync(TestContext.Current.CancellationToken);

    public ValueTask DisposeAsync() =>
        _testDatabase is null ? ValueTask.CompletedTask : _testDatabase.DisposeAsync();

    [Fact]
    public async Task Calendar_index_inventory_is_exactly_the_ratified_set()
    {
        await using var database = _testDatabase.CreateDbContext();
        var names = await ReadCalendarIndexNamesAsync(database);
        Assert.Equal(RatifiedCalendarIndexNames.OrderBy(name => name, StringComparer.Ordinal), names.OrderBy(name => name, StringComparer.Ordinal));
        Assert.DoesNotContain("ix_calendar_entries_archived_by_employee_id", names);
        Assert.DoesNotContain("ix_calendar_entries_cancelled_by_employee_id", names);
        Assert.DoesNotContain("ix_calendar_entry_participants_added_by_employee_id", names);
        Assert.DoesNotContain("ix_calendar_entry_participants_employee_id", names);
    }

    [Fact]
    public async Task Upgrade_from_AddEmployeeProfiles_creates_calendar_tables_and_preserves_employees()
    {
        await using var upgradeDatabase = await fixture.CreateTestDatabaseAsync(
            "20260924232808_AddProfiles",
            TestContext.Current.CancellationToken);
        var employeeId = Guid.Empty;
        await using (var before = upgradeDatabase.CreateDbContext())
        {
            var employee = NewEmployee("Pre Calendar Upgrade");
            await PostgreSqlUpgradePathTestHelpers.InsertEmployeeForOldSchemaAsync(
                before,
                employee,
                TestContext.Current.CancellationToken);
            employeeId = employee.Id;
            Assert.False(await TableExistsAsync(before, "calendar_entries"));
        }

        await upgradeDatabase.MigrateToAsync("20260924232813_AddCalendar", TestContext.Current.CancellationToken);

        await using var after = upgradeDatabase.CreateDbContext();
        Assert.True(await after.Employees.AnyAsync(item => item.Id == employeeId, TestContext.Current.CancellationToken));
        Assert.True(await TableExistsAsync(after, "calendar_entries"));
        Assert.True(await TableExistsAsync(after, "calendar_entry_participants"));
        Assert.True(await TableExistsAsync(after, "calendar_external_participants"));
        var names = await ReadCalendarIndexNamesAsync(after);
        Assert.Equal(
            RatifiedCalendarIndexNames.OrderBy(name => name, StringComparer.Ordinal),
            names.OrderBy(name => name, StringComparer.Ordinal));
        var applied = await after.Database.GetAppliedMigrationsAsync(TestContext.Current.CancellationToken);
        MigrationHistoryAssert.AppliedThrough(after, applied, "20260924232813_AddCalendar");
        Assert.Contains(applied, id => id.Contains("AddCalendar", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Participant_put_rolls_back_when_audit_insert_fails()
    {
        await using var setup = _testDatabase.CreateDbContext();
        var creator = await SeedEmployeeAsync(setup, "Atomic Creator", roleId: FoundationReferenceData.Roles.CeoId);
        var existingAttendee = await SeedEmployeeAsync(setup, "Atomic Existing");
        var addedAttendee = await SeedEmployeeAsync(setup, "Atomic Added");
        var commands = CreateCommandService(setup);
        var created = await commands.CreateAsync(
            creator.Id,
            ClientMeetingCreate("Atomic Client", existingAttendee.Id),
            TestContext.Current.CancellationToken);
        var success = Assert.IsType<CalendarCreateResult.Success>(created);

        await using var beforeContext = _testDatabase.CreateDbContext();
        var beforeEntry = await beforeContext.CalendarEntries.AsNoTracking().SingleAsync(
            item => item.Id == success.Entry.Id,
            TestContext.Current.CancellationToken);
        var beforeParticipants = await beforeContext.CalendarEntryParticipants.AsNoTracking()
            .Where(item => item.CalendarEntryId == success.Entry.Id)
            .ToListAsync(TestContext.Current.CancellationToken);
        var successAuditsBefore = await beforeContext.SharedAuditEvents.CountAsync(
            item =>
                item.ResourceId == success.Entry.Id &&
                item.ActionCode == CalendarAuditCodes.CalendarParticipantsChanged,
            TestContext.Current.CancellationToken);

        await InstallAuditInsertFailureTriggerAsync(beforeContext);
        try
        {
            await using var mutateContext = _testDatabase.CreateDbContext();
            var mutateCommands = CreateCommandService(mutateContext);
            var exception = await Assert.ThrowsAnyAsync<Exception>(() =>
                mutateCommands.ReplaceParticipantsAsync(
                    creator.Id,
                    success.Entry.Id,
                    new CalendarParticipantsPutDocument
                    {
                        RowVersion = beforeEntry.RowVersion,
                        InternalParticipants =
                        [
                            new CalendarInternalParticipantPutItem(creator.Id, CalendarParticipantRoles.Organizer),
                            new CalendarInternalParticipantPutItem(addedAttendee.Id, CalendarParticipantRoles.Attendee),
                        ],
                        ExternalParticipants = [],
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
        var afterEntry = await verify.CalendarEntries.AsNoTracking().SingleAsync(
            item => item.Id == success.Entry.Id,
            TestContext.Current.CancellationToken);
        var afterParticipants = await verify.CalendarEntryParticipants.AsNoTracking()
            .Where(item => item.CalendarEntryId == success.Entry.Id)
            .ToListAsync(TestContext.Current.CancellationToken);
        Assert.Equal(beforeEntry.UpdatedAt, afterEntry.UpdatedAt);
        Assert.Equal(beforeEntry.RowVersion, afterEntry.RowVersion);
        Assert.Equal(
            beforeParticipants.Select(item => (item.Id, item.EmployeeId, item.RemovedAt)).OrderBy(item => item.Id),
            afterParticipants.Select(item => (item.Id, item.EmployeeId, item.RemovedAt)).OrderBy(item => item.Id));
        Assert.DoesNotContain(afterParticipants, item => item.EmployeeId == addedAttendee.Id);
        Assert.Contains(
            afterParticipants,
            item => item.EmployeeId == existingAttendee.Id && item.RemovedAt == null);
        Assert.Equal(
            successAuditsBefore,
            await verify.SharedAuditEvents.CountAsync(
                item =>
                    item.ResourceId == success.Entry.Id &&
                    item.ActionCode == CalendarAuditCodes.CalendarParticipantsChanged,
                TestContext.Current.CancellationToken));
        Assert.False(await TestTriggerExistsAsync(verify));

        var recovered = await CreateCommandService(verify).ReplaceParticipantsAsync(
            creator.Id,
            success.Entry.Id,
            new CalendarParticipantsPutDocument
            {
                RowVersion = afterEntry.RowVersion,
                InternalParticipants =
                [
                    new CalendarInternalParticipantPutItem(creator.Id, CalendarParticipantRoles.Organizer),
                    new CalendarInternalParticipantPutItem(addedAttendee.Id, CalendarParticipantRoles.Attendee),
                ],
                ExternalParticipants = [],
            },
            TestContext.Current.CancellationToken);
        Assert.IsType<CalendarParticipantsPutResult.Success>(recovered);
        Assert.False(await TestTriggerExistsAsync(verify));
    }

    [Fact]
    public async Task Duplicate_external_and_internal_participant_ids_return_validation_failed()
    {
        await using var database = _testDatabase.CreateDbContext();
        var creator = await SeedEmployeeAsync(database, "Dup Creator", roleId: FoundationReferenceData.Roles.CeoId);
        var commands = CreateCommandService(database);
        var created = Assert.IsType<CalendarCreateResult.Success>(
            await commands.CreateAsync(creator.Id, ClientMeetingCreate("Dup Entry"), TestContext.Current.CancellationToken));
        var seeded = Assert.IsType<CalendarParticipantsPutResult.Success>(
            await commands.ReplaceParticipantsAsync(
                creator.Id,
                created.Entry.Id,
                new CalendarParticipantsPutDocument
                {
                    RowVersion = created.Entry.RowVersion,
                    InternalParticipants =
                    [
                        new CalendarInternalParticipantPutItem(creator.Id, CalendarParticipantRoles.Organizer),
                    ],
                    ExternalParticipants =
                    [
                        new CalendarExternalParticipantPutItem(null, "Guest", null, null),
                    ],
                },
                TestContext.Current.CancellationToken));
        var externalId = seeded.Entry.ExternalParticipants.Single().ExternalParticipantId;

        var duplicateExternal = await commands.ReplaceParticipantsAsync(
            creator.Id,
            created.Entry.Id,
            new CalendarParticipantsPutDocument
            {
                RowVersion = seeded.Entry.RowVersion,
                InternalParticipants =
                [
                    new CalendarInternalParticipantPutItem(creator.Id, CalendarParticipantRoles.Organizer),
                ],
                ExternalParticipants =
                [
                    new CalendarExternalParticipantPutItem(externalId, "Guest", null, null),
                    new CalendarExternalParticipantPutItem(externalId, "Guest Two", null, null),
                ],
            },
            TestContext.Current.CancellationToken);
        var externalFailed = Assert.IsType<CalendarParticipantsPutResult.ValidationFailed>(duplicateExternal);
        Assert.Contains("Duplicate", externalFailed.Detail, StringComparison.OrdinalIgnoreCase);

        var unknownExternal = await commands.ReplaceParticipantsAsync(
            creator.Id,
            created.Entry.Id,
            new CalendarParticipantsPutDocument
            {
                RowVersion = seeded.Entry.RowVersion,
                InternalParticipants =
                [
                    new CalendarInternalParticipantPutItem(creator.Id, CalendarParticipantRoles.Organizer),
                ],
                ExternalParticipants =
                [
                    new CalendarExternalParticipantPutItem(Guid.NewGuid(), "Unknown", null, null),
                ],
            },
            TestContext.Current.CancellationToken);
        Assert.IsType<CalendarParticipantsPutResult.ValidationFailed>(unknownExternal);

        var duplicateInternal = await commands.ReplaceParticipantsAsync(
            creator.Id,
            created.Entry.Id,
            new CalendarParticipantsPutDocument
            {
                RowVersion = seeded.Entry.RowVersion,
                InternalParticipants =
                [
                    new CalendarInternalParticipantPutItem(creator.Id, CalendarParticipantRoles.Organizer),
                    new CalendarInternalParticipantPutItem(creator.Id, CalendarParticipantRoles.Attendee),
                ],
                ExternalParticipants = [],
            },
            TestContext.Current.CancellationToken);
        var internalFailed = Assert.IsType<CalendarParticipantsPutResult.ValidationFailed>(duplicateInternal);
        Assert.Contains("Duplicate", internalFailed.Detail, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ListAsync_orders_by_explicit_utc_conversion_under_two_session_time_zones()
    {
        var interceptor = new CalendarSqlCaptureInterceptor();
        await using var database = _testDatabase.CreateDbContext(interceptor);
        var (creator, subjectId) = await SeedLinkedEmployeeAsync(database, "Sort CEO", roleId: FoundationReferenceData.Roles.CeoId);
        var allDay = NewEntry(
            creator.Id,
            CalendarEntryTypes.DepartmentMeeting,
            title: "All Day Midnight",
            departmentId: FoundationReferenceData.Departments.MarketingId,
            isAllDay: true,
            startDate: new DateOnly(2026, 10, 1),
            endDate: new DateOnly(2026, 10, 1));
        var timedWouldLeadUnderEastern = NewEntry(
            creator.Id,
            CalendarEntryTypes.OnSiteMeeting,
            title: "Timed 0030 UTC",
            isAllDay: false,
            startsAt: new DateTimeOffset(2026, 10, 1, 0, 30, 0, TimeSpan.Zero),
            endsAt: new DateTimeOffset(2026, 10, 1, 1, 30, 0, TimeSpan.Zero),
            timeZoneId: "Etc/UTC");
        var laterAllDay = NewEntry(
            creator.Id,
            CalendarEntryTypes.DepartmentMeeting,
            title: "Later All Day",
            departmentId: FoundationReferenceData.Departments.MarketingId,
            isAllDay: true,
            startDate: new DateOnly(2026, 10, 2),
            endDate: new DateOnly(2026, 10, 2));
        database.CalendarEntries.AddRange(allDay, timedWouldLeadUnderEastern, laterAllDay);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);

        var queries = CreateQueryService(database, subjectId);
        var listQuery = new CalendarListQuery(
            CalendarListFilters.All,
            CalendarStatusFilters.Any,
            null,
            new DateOnly(2026, 10, 1),
            new DateOnly(2026, 10, 2),
            null,
            1,
            25,
            null);

        await using var connection = (NpgsqlConnection)database.Database.GetDbConnection();
        if (connection.State != System.Data.ConnectionState.Open)
        {
            await connection.OpenAsync(TestContext.Current.CancellationToken);
        }

        async Task<IReadOnlyList<Guid>> ListIdsAsync(string timeZone)
        {
            interceptor.Commands.Clear();
            await using var setTz = connection.CreateCommand();
            setTz.CommandText = $"SET TIME ZONE '{timeZone}'";
            await setTz.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
            var result = await queries.ListAsync(listQuery, TestContext.Current.CancellationToken);
            return result.Items.Select(item => item.Id).ToArray();
        }

        var utcOrder = await ListIdsAsync("UTC");
        var easternOrder = await ListIdsAsync("America/New_York");
        Assert.Equal(utcOrder, easternOrder);
        Assert.Equal(new[] { allDay.Id, timedWouldLeadUnderEastern.Id, laterAllDay.Id }, utcOrder.ToArray());

        var listSql = interceptor.Commands.Last(sql =>
            sql.Contains("calendar_entries", StringComparison.OrdinalIgnoreCase) &&
            sql.Contains("ORDER BY", StringComparison.OrdinalIgnoreCase));
        Assert.True(
            CalendarUtcSortSql.ContainsExplicitUtcStartDateConversion(listSql),
            $"Expected explicit UTC conversion of start_date, got: {listSql}");
    }

    [Fact]
    public async Task Overflowing_list_query_does_not_execute_calendar_entries_query()
    {
        var interceptor = new CalendarSqlCaptureInterceptor();
        await using var database = _testDatabase.CreateDbContext(interceptor);
        var (_, subjectId) = await SeedLinkedEmployeeAsync(database, "Overflow CEO", roleId: FoundationReferenceData.Roles.CeoId);
        interceptor.Commands.Clear();
        var queries = CreateQueryService(database, subjectId);
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            queries.ListAsync(
                new CalendarListQuery(
                    CalendarListFilters.All,
                    CalendarStatusFilters.Scheduled,
                    null,
                    null,
                    DateOnly.MaxValue,
                    null,
                    int.MaxValue,
                    2,
                    null),
                TestContext.Current.CancellationToken));
        Assert.DoesNotContain(
            interceptor.Commands,
            sql => sql.Contains("calendar_entries", StringComparison.OrdinalIgnoreCase));

        interceptor.Commands.Clear();
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            queries.ListAsync(
                new CalendarListQuery(
                    CalendarListFilters.All,
                    CalendarStatusFilters.Scheduled,
                    null,
                    null,
                    DateOnly.MaxValue,
                    null,
                    1,
                    25,
                    null),
                TestContext.Current.CancellationToken));
        Assert.DoesNotContain(
            interceptor.Commands,
            sql => sql.Contains("calendar_entries", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Create_and_put_enforce_199_200_201_and_100_101_participant_limits()
    {
        await using var database = _testDatabase.CreateDbContext();
        var creator = await SeedEmployeeAsync(database, "Limit Creator", roleId: FoundationReferenceData.Roles.CeoId);
        var others = new List<Employee>(201);
        for (var index = 0; index < 201; index++)
        {
            others.Add(NewEmployee($"Limit {index}"));
        }

        database.Employees.AddRange(others);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        var commands = CreateCommandService(database);

        var create199 = await commands.CreateAsync(
            creator.Id,
            ClientMeetingCreate(
                "Create 199",
                others.Take(199).Select(item => item.Id).ToArray()),
            TestContext.Current.CancellationToken);
        Assert.IsType<CalendarCreateResult.Success>(create199);

        var create200 = await commands.CreateAsync(
            creator.Id,
            ClientMeetingCreate(
                "Create 200",
                others.Take(200).Select(item => item.Id).ToArray()),
            TestContext.Current.CancellationToken);
        Assert.IsType<CalendarCreateResult.ValidationFailed>(create200);

        var putHost = Assert.IsType<CalendarCreateResult.Success>(
            await commands.CreateAsync(creator.Id, ClientMeetingCreate("Put Limits"), TestContext.Current.CancellationToken));

        var put200 = await commands.ReplaceParticipantsAsync(
            creator.Id,
            putHost.Entry.Id,
            new CalendarParticipantsPutDocument
            {
                RowVersion = putHost.Entry.RowVersion,
                InternalParticipants = others.Take(199)
                    .Select(item => new CalendarInternalParticipantPutItem(item.Id, CalendarParticipantRoles.Attendee))
                    .Prepend(new CalendarInternalParticipantPutItem(creator.Id, CalendarParticipantRoles.Organizer))
                    .ToArray(),
                ExternalParticipants = [],
            },
            TestContext.Current.CancellationToken);
        var put200Success = Assert.IsType<CalendarParticipantsPutResult.Success>(put200);

        var put201 = await commands.ReplaceParticipantsAsync(
            creator.Id,
            putHost.Entry.Id,
            new CalendarParticipantsPutDocument
            {
                RowVersion = put200Success.Entry.RowVersion,
                InternalParticipants = others.Take(200)
                    .Select(item => new CalendarInternalParticipantPutItem(item.Id, CalendarParticipantRoles.Attendee))
                    .Prepend(new CalendarInternalParticipantPutItem(creator.Id, CalendarParticipantRoles.Organizer))
                    .ToArray(),
                ExternalParticipants = [],
            },
            TestContext.Current.CancellationToken);
        Assert.IsType<CalendarParticipantsPutResult.ValidationFailed>(put201);

        var externals100 = Enumerable.Range(0, 100)
            .Select(index => new CalendarExternalParticipantPutItem(null, $"Guest {index}", null, null))
            .ToArray();
        var externals100Result = await commands.ReplaceParticipantsAsync(
            creator.Id,
            putHost.Entry.Id,
            new CalendarParticipantsPutDocument
            {
                RowVersion = put200Success.Entry.RowVersion,
                InternalParticipants =
                [
                    new CalendarInternalParticipantPutItem(creator.Id, CalendarParticipantRoles.Organizer),
                ],
                ExternalParticipants = externals100,
            },
            TestContext.Current.CancellationToken);
        var externals100Success = Assert.IsType<CalendarParticipantsPutResult.Success>(externals100Result);

        var externals101 = Enumerable.Range(0, 101)
            .Select(index => new CalendarExternalParticipantPutItem(null, $"Guest {index}", null, null))
            .ToArray();
        var externals101Result = await commands.ReplaceParticipantsAsync(
            creator.Id,
            putHost.Entry.Id,
            new CalendarParticipantsPutDocument
            {
                RowVersion = externals100Success.Entry.RowVersion,
                InternalParticipants =
                [
                    new CalendarInternalParticipantPutItem(creator.Id, CalendarParticipantRoles.Organizer),
                ],
                ExternalParticipants = externals101,
            },
            TestContext.Current.CancellationToken);
        Assert.IsType<CalendarParticipantsPutResult.ValidationFailed>(externals101Result);
    }

    private static DatabaseCalendarCommandService CreateCommandService(InternalSystemDbContext database) =>
        new(database, new SharedAuditEventWriter(database), TimeProvider.System);

    private static DatabaseCalendarQueryService CreateQueryService(InternalSystemDbContext database, string subjectId) =>
        new(
            database,
            TimeProvider.System,
            new FixedIdentityAccessor(IdentityProvider, IdentityTenant, subjectId),
            new DatabaseCurrentEmployeeContextResolver(database));

    private static CalendarCreateDocument ClientMeetingCreate(string title, params Guid[] otherEmployeeIds) =>
        new()
        {
            EntryType = CalendarEntryTypes.ClientMeeting,
            Title = title,
            IsAllDay = true,
            LocationType = CalendarLocationTypes.Unspecified,
            StartDate = new DateOnly(2026, 10, 5),
            EndDate = new DateOnly(2026, 10, 5),
            ClientNameSnapshot = "Acme",
            InternalParticipants = otherEmployeeIds
                .Select(id => new CalendarInternalParticipantCreateItem(id, CalendarParticipantRoles.Attendee))
                .ToArray(),
        };

    private static CalendarEntry NewEntry(
        Guid creatorId,
        string entryType,
        string title,
        string? projectScope = null,
        Guid? departmentId = null,
        string? clientNameSnapshot = null,
        bool isAllDay = true,
        DateOnly? startDate = null,
        DateOnly? endDate = null,
        DateTimeOffset? startsAt = null,
        DateTimeOffset? endsAt = null,
        string? timeZoneId = null) =>
        new(
            Guid.NewGuid(),
            entryType,
            title,
            null,
            projectScope,
            departmentId,
            clientNameSnapshot,
            isAllDay,
            startDate,
            endDate,
            startsAt,
            endsAt,
            timeZoneId,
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
        Guid? roleId = null) =>
        (await SeedLinkedEmployeeAsync(database, displayName, roleId)).Employee;

    private static async Task<(Employee Employee, string SubjectId)> SeedLinkedEmployeeAsync(
        InternalSystemDbContext database,
        string displayName,
        Guid? roleId = null)
    {
        var employee = NewEmployee(displayName);
        var subjectId = employee.Id.ToString("D"); // the request identity's subject is employees.id (D-035)
        database.Employees.Add(employee);
        database.EmployeeIdentityLinks.Add(new EmployeeIdentityLink
        {
            Id = Guid.NewGuid(),
            EmployeeId = employee.Id,
            IdentityProvider = IdentityProvider,
            TenantId = IdentityTenant,
            SubjectId = subjectId,
            LinkedAt = DateTimeOffset.UtcNow,
        });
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

        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        return (employee, subjectId);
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

    private static async Task InstallAuditInsertFailureTriggerAsync(InternalSystemDbContext database) =>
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

    private static async Task RemoveAuditInsertFailureTriggerAsync(InternalSystemDbContext database) =>
        await ExecuteAsync(
            database,
            """
            DROP TRIGGER IF EXISTS trg_test_fail_shared_audit_insert ON internal.shared_audit_events;
            DROP FUNCTION IF EXISTS internal.test_fail_shared_audit_insert();
            """);

    private static async Task<bool> TestTriggerExistsAsync(InternalSystemDbContext database)
    {
        var connection = (NpgsqlConnection)database.Database.GetDbConnection();
        if (connection.State != System.Data.ConnectionState.Open)
        {
            await connection.OpenAsync(TestContext.Current.CancellationToken);
        }

        await using var command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT EXISTS (
              SELECT 1
              FROM pg_trigger t
              JOIN pg_class c ON c.oid = t.tgrelid
              JOIN pg_namespace n ON n.oid = c.relnamespace
              WHERE n.nspname = 'internal'
                AND NOT t.tgisinternal
                AND t.tgname = 'trg_test_fail_shared_audit_insert')
            """;
        return (bool)(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken))!;
    }

    private static async Task ExecuteAsync(InternalSystemDbContext database, string sql)
    {
        var connection = (NpgsqlConnection)database.Database.GetDbConnection();
        if (connection.State != System.Data.ConnectionState.Open)
        {
            await connection.OpenAsync(TestContext.Current.CancellationToken);
        }

        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }

    private static async Task<HashSet<string>> ReadCalendarIndexNamesAsync(InternalSystemDbContext database)
    {
        var connection = (NpgsqlConnection)database.Database.GetDbConnection();
        if (connection.State != System.Data.ConnectionState.Open)
        {
            await connection.OpenAsync(TestContext.Current.CancellationToken);
        }

        await using var command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT indexname
            FROM pg_indexes
            WHERE schemaname = 'internal'
              AND tablename IN ('calendar_entries', 'calendar_entry_participants', 'calendar_external_participants')
            """;
        var names = new HashSet<string>(StringComparer.Ordinal);
        await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
        while (await reader.ReadAsync(TestContext.Current.CancellationToken))
        {
            names.Add(reader.GetString(0));
        }

        return names;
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

    private sealed class FixedIdentityAccessor(string provider, string? tenantId, string subjectId)
        : IExternalRequestIdentityAccessor
    {
        public ValueTask<ExternalRequestIdentity> ReadAsync(CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(new ExternalRequestIdentity(true, provider, tenantId, subjectId));
    }

    private sealed class CalendarSqlCaptureInterceptor : DbCommandInterceptor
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
}
