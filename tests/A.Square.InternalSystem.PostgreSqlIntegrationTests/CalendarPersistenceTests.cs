using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Calendar.Application;
using A.Square.InternalSystem.Calendar.Domain;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace A.Square.InternalSystem.PostgreSqlIntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class CalendarPersistenceTests(PostgreSqlFixture fixture) : IAsyncLifetime
{
    private PostgreSqlTestDatabase _testDatabase = null!;

    public async ValueTask InitializeAsync() =>
        _testDatabase = await fixture.CreateTestDatabaseAsync(TestContext.Current.CancellationToken);

    public ValueTask DisposeAsync() =>
        _testDatabase is null ? ValueTask.CompletedTask : _testDatabase.DisposeAsync();

    [Fact]
    public async Task AddCalendarEntries_migration_creates_calendar_tables_and_constraints()
    {
        await using var database = _testDatabase.CreateDbContext();
        var applied = await database.Database.GetAppliedMigrationsAsync(TestContext.Current.CancellationToken);
        Assert.Contains(applied, id => id.Contains("AddCalendar", StringComparison.Ordinal));

        var names = await ReadConstraintNamesAsync(database);
        Assert.Contains("ck_calendar_entries_entry_type", names);
        Assert.Contains("ck_calendar_entries_all_day_xor_timed", names);
        Assert.Contains("ux_calendar_entry_participants_active_pair", names);
        Assert.True(await TableExistsAsync(database, "calendar_entries"));
        Assert.True(await TableExistsAsync(database, "calendar_entry_participants"));
        Assert.True(await TableExistsAsync(database, "calendar_external_participants"));
    }

    [Fact]
    public async Task Check_constraints_reject_invalid_calendar_shapes()
    {
        await using var database = _testDatabase.CreateDbContext();
        var creator = await SeedEmployeeAsync(database, "Calendar Creator");

        await Assert.ThrowsAsync<DbUpdateException>(() =>
            SaveEntryAsync(database, NewEntry(
                creator.Id,
                CalendarEntryTypes.Project,
                title: "Bad Project Timed",
                projectScope: CalendarProjectScopes.Department,
                departmentId: FoundationReferenceData.Departments.MarketingId,
                isAllDay: false,
                startDate: null,
                endDate: null,
                startsAt: DateTimeOffset.UtcNow,
                endsAt: DateTimeOffset.UtcNow.AddHours(1),
                timeZoneId: "Etc/UTC")));
        database.ChangeTracker.Clear();

        await Assert.ThrowsAsync<DbUpdateException>(() =>
            SaveEntryAsync(database, NewEntry(
                creator.Id,
                CalendarEntryTypes.Project,
                title: "Bad CompanyWide Dept",
                projectScope: CalendarProjectScopes.CompanyWide,
                departmentId: FoundationReferenceData.Departments.MarketingId,
                isAllDay: true,
                startDate: new DateOnly(2026, 10, 1),
                endDate: new DateOnly(2026, 10, 15))));
        database.ChangeTracker.Clear();

        await Assert.ThrowsAsync<DbUpdateException>(() =>
            SaveEntryAsync(database, NewEntry(
                creator.Id,
                CalendarEntryTypes.DepartmentMeeting,
                title: "Bad Date Order",
                departmentId: FoundationReferenceData.Departments.MarketingId,
                isAllDay: true,
                startDate: new DateOnly(2026, 10, 5),
                endDate: new DateOnly(2026, 10, 1))));
        database.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Partial_unique_index_blocks_two_active_participant_pairs()
    {
        await using var database = _testDatabase.CreateDbContext();
        var creator = await SeedEmployeeAsync(database, "Participant Owner");
        var entry = NewEntry(
            creator.Id,
            CalendarEntryTypes.DepartmentMeeting,
            title: "Unique Pair",
            departmentId: FoundationReferenceData.Departments.MarketingId,
            isAllDay: true,
            startDate: new DateOnly(2026, 10, 1),
            endDate: new DateOnly(2026, 10, 1));
        database.CalendarEntries.Add(entry);
        var first = new CalendarEntryParticipant(
            Guid.NewGuid(),
            entry.Id,
            creator.Id,
            CalendarParticipantRoles.Organizer,
            creator.Id,
            DateTimeOffset.UtcNow);
        database.CalendarEntryParticipants.Add(first);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);

        database.CalendarEntryParticipants.Add(new CalendarEntryParticipant(
            Guid.NewGuid(),
            entry.Id,
            creator.Id,
            CalendarParticipantRoles.Attendee,
            creator.Id,
            DateTimeOffset.UtcNow));
        await Assert.ThrowsAsync<DbUpdateException>(() =>
            database.SaveChangesAsync(TestContext.Current.CancellationToken));
        database.ChangeTracker.Clear();

        var tracked = await database.CalendarEntryParticipants.SingleAsync(
            x => x.Id == first.Id,
            TestContext.Current.CancellationToken);
        tracked.RemovedAt = DateTimeOffset.UtcNow;
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);

        database.CalendarEntryParticipants.Add(new CalendarEntryParticipant(
            Guid.NewGuid(),
            entry.Id,
            creator.Id,
            CalendarParticipantRoles.Attendee,
            creator.Id,
            DateTimeOffset.UtcNow));
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Hard_delete_of_calendar_entities_is_prohibited_and_rows_remain()
    {
        await using var database = _testDatabase.CreateDbContext();
        var creator = await SeedEmployeeAsync(database, "Delete Ban Creator");
        var entry = NewEntry(
            creator.Id,
            CalendarEntryTypes.ClientMeeting,
            title: "Client History",
            clientNameSnapshot: "Acme",
            isAllDay: true,
            startDate: new DateOnly(2026, 10, 5),
            endDate: new DateOnly(2026, 10, 5));
        var participant = new CalendarEntryParticipant(
            Guid.NewGuid(),
            entry.Id,
            creator.Id,
            CalendarParticipantRoles.Organizer,
            creator.Id,
            DateTimeOffset.UtcNow);
        var external = new CalendarExternalParticipant(
            Guid.NewGuid(),
            entry.Id,
            "External Guest",
            null,
            "guest@example.com",
            DateTimeOffset.UtcNow);
        database.CalendarEntries.Add(entry);
        database.CalendarEntryParticipants.Add(participant);
        database.CalendarExternalParticipants.Add(external);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);

        database.CalendarExternalParticipants.Remove(external);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            database.SaveChangesAsync(TestContext.Current.CancellationToken));
        database.ChangeTracker.Clear();

        database.CalendarEntryParticipants.Remove(
            await database.CalendarEntryParticipants.SingleAsync(x => x.Id == participant.Id, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            database.SaveChangesAsync(TestContext.Current.CancellationToken));
        database.ChangeTracker.Clear();

        database.CalendarEntries.Remove(
            await database.CalendarEntries.SingleAsync(x => x.Id == entry.Id, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            database.SaveChangesAsync(TestContext.Current.CancellationToken));
        database.ChangeTracker.Clear();

        Assert.True(await database.CalendarEntries.AnyAsync(x => x.Id == entry.Id, TestContext.Current.CancellationToken));
        Assert.True(await database.CalendarEntryParticipants.AnyAsync(x => x.Id == participant.Id, TestContext.Current.CancellationToken));
        Assert.True(await database.CalendarExternalParticipants.AnyAsync(x => x.Id == external.Id, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Visibility_includes_active_ClientMeeting_participant_and_hides_other_department_Projects()
    {
        await using var database = _testDatabase.CreateDbContext();
        var marketingEmployee = await SeedEmployeeAsync(
            database,
            "Marketing Viewer",
            departmentId: FoundationReferenceData.Departments.MarketingId);
        var committee = await SeedEmployeeAsync(database, "Committee Viewer", committeeMember: true);
        var admin = await SeedEmployeeAsync(
            database,
            "Admin Viewer",
            roleId: FoundationReferenceData.Roles.AdministrationId);

        var clientMeeting = NewEntry(
            committee.Id,
            CalendarEntryTypes.ClientMeeting,
            title: "Secret Client",
            clientNameSnapshot: "Acme",
            isAllDay: true,
            startDate: new DateOnly(2026, 10, 5),
            endDate: new DateOnly(2026, 10, 5));
        var marketingProject = NewEntry(
            admin.Id,
            CalendarEntryTypes.Project,
            title: "Marketing Project",
            projectScope: CalendarProjectScopes.Department,
            departmentId: FoundationReferenceData.Departments.MarketingId,
            isAllDay: true,
            startDate: new DateOnly(2026, 10, 1),
            endDate: new DateOnly(2026, 10, 15));
        var itProject = NewEntry(
            admin.Id,
            CalendarEntryTypes.Project,
            title: "IT Project",
            projectScope: CalendarProjectScopes.Department,
            departmentId: FoundationReferenceData.Departments.ItSolutionsId,
            isAllDay: true,
            startDate: new DateOnly(2026, 10, 1),
            endDate: new DateOnly(2026, 10, 15));
        database.CalendarEntries.AddRange(clientMeeting, marketingProject, itProject);
        database.CalendarEntryParticipants.Add(new CalendarEntryParticipant(
            Guid.NewGuid(),
            clientMeeting.Id,
            marketingEmployee.Id,
            CalendarParticipantRoles.Attendee,
            committee.Id,
            DateTimeOffset.UtcNow));
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);

        var marketingContext = new CurrentEmployeeAuthorizationContext(
            marketingEmployee.Id,
            "Active",
            FoundationReferenceData.Departments.MarketingId,
            [],
            []);
        var committeeContext = new CurrentEmployeeAuthorizationContext(
            committee.Id,
            "Active",
            null,
            [],
            [new ActiveOrganizationalGroup(
                FoundationReferenceData.OrganizationalGroups.AdministrationCommitteeId,
                CalendarAuthorization.AdministrationCommitteeGroupCode)]);
        var adminContext = new CurrentEmployeeAuthorizationContext(
            admin.Id,
            "Active",
            null,
            [new ActiveRoleGrant("Administration", null)],
            []);

        var marketingVisible = await database.CalendarEntries.AsNoTracking()
            .WhereVisibleTo(marketingContext, database.CalendarEntryParticipants)
            .Select(entry => entry.Id)
            .ToListAsync(TestContext.Current.CancellationToken);
        Assert.Contains(marketingProject.Id, marketingVisible);
        Assert.DoesNotContain(itProject.Id, marketingVisible);
        Assert.Contains(clientMeeting.Id, marketingVisible);

        var committeeVisible = await database.CalendarEntries.AsNoTracking()
            .WhereVisibleTo(committeeContext, database.CalendarEntryParticipants)
            .Select(entry => entry.Id)
            .ToListAsync(TestContext.Current.CancellationToken);
        Assert.Contains(clientMeeting.Id, committeeVisible);

        var adminVisible = await database.CalendarEntries.AsNoTracking()
            .WhereVisibleTo(adminContext, database.CalendarEntryParticipants)
            .Select(entry => entry.Id)
            .ToListAsync(TestContext.Current.CancellationToken);
        Assert.Contains(marketingProject.Id, adminVisible);
        Assert.Contains(itProject.Id, adminVisible);
        Assert.Contains(clientMeeting.Id, adminVisible);
    }

    [Fact]
    public async Task List_sort_expression_is_utc_stable_across_session_time_zones()
    {
        await using var database = _testDatabase.CreateDbContext();
        var creator = await SeedEmployeeAsync(database, "Sort Creator", roleId: FoundationReferenceData.Roles.CeoId);
        var earlyAllDay = NewEntry(
            creator.Id,
            CalendarEntryTypes.DepartmentMeeting,
            title: "Early All Day",
            departmentId: FoundationReferenceData.Departments.MarketingId,
            isAllDay: true,
            startDate: new DateOnly(2026, 10, 1),
            endDate: new DateOnly(2026, 10, 1));
        var timed = NewEntry(
            creator.Id,
            CalendarEntryTypes.OnSiteMeeting,
            title: "Timed Mid",
            isAllDay: false,
            startsAt: new DateTimeOffset(2026, 10, 1, 12, 0, 0, TimeSpan.Zero),
            endsAt: new DateTimeOffset(2026, 10, 1, 13, 0, 0, TimeSpan.Zero),
            timeZoneId: "Etc/UTC");
        var lateAllDay = NewEntry(
            creator.Id,
            CalendarEntryTypes.DepartmentMeeting,
            title: "Late All Day",
            departmentId: FoundationReferenceData.Departments.MarketingId,
            isAllDay: true,
            startDate: new DateOnly(2026, 10, 2),
            endDate: new DateOnly(2026, 10, 2));
        database.CalendarEntries.AddRange(earlyAllDay, timed, lateAllDay);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);

        var sortQuery = DatabaseCalendarQueryService.ApplyUtcInstantOrdering(
            database.CalendarEntries.AsNoTracking()
                .Where(entry => entry.CreatedByEmployeeId == creator.Id));
        var sql = sortQuery.ToQueryString();
        Assert.True(
            CalendarUtcSortSql.ContainsExplicitUtcStartDateConversion(sql),
            $"Expected explicit UTC conversion of start_date, got: {sql}");

        await using var connection = (NpgsqlConnection)database.Database.GetDbConnection();
        if (connection.State != System.Data.ConnectionState.Open)
        {
            await connection.OpenAsync(TestContext.Current.CancellationToken);
        }

        async Task<Guid[]> ReadOrderedIdsAsync(string timeZone)
        {
            await using var setTz = connection.CreateCommand();
            setTz.CommandText = $"SET TIME ZONE '{timeZone}'";
            await setTz.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
            return await sortQuery.Select(entry => entry.Id).ToArrayAsync(TestContext.Current.CancellationToken);
        }

        var utcOrder = await ReadOrderedIdsAsync("UTC");
        var riyadhOrder = await ReadOrderedIdsAsync("Asia/Riyadh");
        Assert.Equal(utcOrder, riyadhOrder);
        Assert.Equal([earlyAllDay.Id, timed.Id, lateAllDay.Id], utcOrder);
    }

    private static async Task SaveEntryAsync(InternalSystemDbContext database, CalendarEntry entry)
    {
        database.CalendarEntries.Add(entry);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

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
        Guid? departmentId = null,
        Guid? roleId = null,
        bool committeeMember = false)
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

        if (departmentId is not null)
        {
            database.EmployeeDepartmentMemberships.Add(new EmployeeDepartmentMembership
            {
                Id = Guid.NewGuid(),
                EmployeeId = employee.Id,
                DepartmentId = departmentId.Value,
                StartedAt = DateTimeOffset.UtcNow,
                AssignedByEmployeeId = employee.Id,
                CreatedAt = DateTimeOffset.UtcNow,
            });
        }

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

        if (committeeMember)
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

    private static async Task<HashSet<string>> ReadConstraintNamesAsync(InternalSystemDbContext database)
    {
        var connection = (NpgsqlConnection)database.Database.GetDbConnection();
        if (connection.State != System.Data.ConnectionState.Open)
        {
            await connection.OpenAsync(TestContext.Current.CancellationToken);
        }

        await using var command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT c.conname
            FROM pg_constraint c
            JOIN pg_class t ON t.oid = c.conrelid
            JOIN pg_namespace n ON n.oid = t.relnamespace
            WHERE n.nspname = 'internal'
              AND t.relname LIKE 'calendar%'
            UNION
            SELECT i.relname
            FROM pg_class i
            JOIN pg_namespace n ON n.oid = i.relnamespace
            WHERE n.nspname = 'internal'
              AND i.relkind = 'i'
              AND i.relname LIKE '%calendar%'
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
}
