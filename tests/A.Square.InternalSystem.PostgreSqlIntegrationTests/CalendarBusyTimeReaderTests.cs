using A.Square.InternalSystem.Calendar.Application;
using A.Square.InternalSystem.Calendar.Domain;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence;

namespace A.Square.InternalSystem.PostgreSqlIntegrationTests;

/// <summary>D-043: which Calendar entries occupy time for public meeting availability, against real PostgreSQL.</summary>
[Collection(PostgreSqlCollection.Name)]
public sealed class CalendarBusyTimeReaderTests(PostgreSqlFixture fixture) : IAsyncLifetime
{
    private static readonly DateTimeOffset Day = new(2031, 3, 4, 0, 0, 0, TimeSpan.Zero);

    private PostgreSqlTestDatabase _testDatabase = null!;

    public async ValueTask InitializeAsync() =>
        _testDatabase = await fixture.CreateTestDatabaseAsync(TestContext.Current.CancellationToken);

    public ValueTask DisposeAsync() =>
        _testDatabase is null ? ValueTask.CompletedTask : _testDatabase.DisposeAsync();

    [Fact]
    public async Task Only_scheduled_timed_meetings_are_busy_and_ranges_are_half_open()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var database = _testDatabase.CreateDbContext();
        var creator = NewEmployee();
        database.Employees.Add(creator);
        await database.SaveChangesAsync(ct);

        var client = Timed(creator.Id, CalendarEntryTypes.ClientMeeting, Day.AddHours(7), Day.AddHours(8));
        var onSite = Timed(creator.Id, CalendarEntryTypes.OnSiteMeeting, Day.AddHours(10), Day.AddHours(11));
        var cancelled = Timed(creator.Id, CalendarEntryTypes.ClientMeeting, Day.AddHours(12), Day.AddHours(13), CalendarEntryStatuses.Cancelled);
        var archived = Timed(creator.Id, CalendarEntryTypes.OnSiteMeeting, Day.AddHours(14), Day.AddHours(15), CalendarEntryStatuses.Archived);
        var project = AllDayProject(creator.Id, DateOnly.FromDateTime(Day.UtcDateTime));
        database.CalendarEntries.AddRange(client, onSite, cancelled, archived, project);
        await database.SaveChangesAsync(ct);

        var reader = new DatabaseCalendarBusyTimeReader(database);

        var wholeDay = await reader.GetBusyRangesAsync(Day, Day.AddDays(1), ct);
        Assert.Equal(
            [new CalendarBusyRange(client.StartsAt!.Value, client.EndsAt!.Value), new CalendarBusyRange(onSite.StartsAt!.Value, onSite.EndsAt!.Value)],
            wholeDay);

        // Back-to-back windows do not overlap: [08:00, 10:00) touches neither [07:00, 08:00) nor [10:00, 11:00).
        Assert.Empty(await reader.GetBusyRangesAsync(Day.AddHours(8), Day.AddHours(10), ct));
        Assert.Single(await reader.GetBusyRangesAsync(Day.AddHours(7).AddMinutes(59), Day.AddHours(8).AddMinutes(1), ct));

        // Offsets are compared as instants.
        var amman = TimeSpan.FromHours(3);
        Assert.Single(await reader.GetBusyRangesAsync(
            new DateTimeOffset(2031, 3, 4, 13, 30, 0, amman),
            new DateTimeOffset(2031, 3, 4, 14, 0, 0, amman),
            ct));

        Assert.Empty(await reader.GetBusyRangesAsync(Day.AddDays(1), Day, ct));
    }

    private static CalendarEntry Timed(
        Guid creatorId,
        string type,
        DateTimeOffset startsAt,
        DateTimeOffset endsAt,
        string status = CalendarEntryStatuses.Scheduled)
    {
        var createdAt = startsAt.AddDays(-7);
        var cancelled = status == CalendarEntryStatuses.Cancelled;
        var archived = status == CalendarEntryStatuses.Archived;
        return new CalendarEntry(
            Guid.NewGuid(),
            type,
            "Busy time test",
            description: null,
            projectScope: null,
            departmentId: null,
            clientNameSnapshot: type == CalendarEntryTypes.ClientMeeting ? "Contoso" : null,
            isAllDay: false,
            startDate: null,
            endDate: null,
            startsAt,
            endsAt,
            timeZoneId: "Asia/Amman",
            CalendarLocationTypes.Unspecified,
            locationText: null,
            onlineMeetingUrl: null,
            status,
            creatorId,
            cancelledByEmployeeId: cancelled ? creatorId : null,
            cancelledAt: cancelled ? createdAt : null,
            archivedByEmployeeId: archived ? creatorId : null,
            archivedAt: archived ? createdAt : null,
            createdAt,
            createdAt,
            Guid.NewGuid());
    }

    private static CalendarEntry AllDayProject(Guid creatorId, DateOnly date)
    {
        var createdAt = Day.AddDays(-7);
        return new CalendarEntry(
            Guid.NewGuid(),
            CalendarEntryTypes.Project,
            "All-day project",
            description: null,
            CalendarProjectScopes.CompanyWide,
            departmentId: null,
            clientNameSnapshot: null,
            isAllDay: true,
            startDate: date,
            endDate: date,
            startsAt: null,
            endsAt: null,
            timeZoneId: null,
            CalendarLocationTypes.Unspecified,
            locationText: null,
            onlineMeetingUrl: null,
            CalendarEntryStatuses.Scheduled,
            creatorId,
            cancelledByEmployeeId: null,
            cancelledAt: null,
            archivedByEmployeeId: null,
            archivedAt: null,
            createdAt,
            createdAt,
            Guid.NewGuid());
    }

    private static Employee NewEmployee() => new()
    {
        Id = Guid.NewGuid(),
        EmployeeNumber = Guid.NewGuid().ToString("N"),
        DisplayName = "Busy Time Creator",
        WorkEmail = $"{Guid.NewGuid():N}@example.test",
        EmploymentStatus = EmploymentStatus.Active,
        HiredAt = DateTimeOffset.UtcNow,
        ActivatedAt = DateTimeOffset.UtcNow,
        CreatedAt = DateTimeOffset.UtcNow,
        UpdatedAt = DateTimeOffset.UtcNow,
    };
}
