using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using A.Square.InternalSystem.Calendar.Domain;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace A.Square.InternalSystem.FunctionalTests;

/// <summary>
/// D-043: internal Calendar meetings block public meeting slots, the booking horizon is enforced on writes, and
/// availability names its time zone. The clock is fixed in 2031 so the dates never collide with other tests' bookings.
/// The test intake gate is always open in <c>Asia/Amman</c> (UTC+3), here with a 7 day horizon.
/// </summary>
[Collection(HostCollection.Name)]
public sealed class WebsiteAvailabilityCalendarBlockingTests(InternalSystemWebApplicationFactory factory)
{
    private const string Bookings = "/api/v1/meeting-bookings";

    /// <summary>Monday 2031-03-03 08:00 in Amman.</summary>
    private static readonly DateTimeOffset Now = new(2031, 3, 3, 5, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Amman = TimeSpan.FromHours(3);
    private static readonly DateOnly Today = new(2031, 3, 3);

    [Fact]
    public async Task Scheduled_calendar_meetings_block_public_slots_and_other_entries_do_not()
    {
        var ct = TestContext.Current.CancellationToken;
        using var host = FixedClockHost();
        using var visitor = host.CreateClient();
        var day = Today.AddDays(1);
        var nextDay = Today.AddDays(3);

        await AddCalendarEntriesAsync(host, creator =>
        [
            Timed(creator, CalendarEntryTypes.ClientMeeting, Local(day, 10, 0), Local(day, 11, 0)),
            Timed(creator, CalendarEntryTypes.OnSiteMeeting, Local(day, 14, 15), Local(day, 14, 45)),
            Timed(creator, CalendarEntryTypes.ClientMeeting, Local(day, 16, 0), Local(day, 17, 0), CalendarEntryStatuses.Cancelled),
            Timed(creator, CalendarEntryTypes.OnSiteMeeting, Local(day, 18, 0), Local(day, 19, 0), CalendarEntryStatuses.Archived),
            AllDayProject(creator, day),
            // Runs past midnight into the next local day.
            Timed(creator, CalendarEntryTypes.OnSiteMeeting, Local(nextDay.AddDays(-1), 23, 0), Local(nextDay, 1, 0)),
        ], ct);

        var (zone, slots) = await AvailabilityAsync(visitor, day, 30, ct);
        Assert.Equal("Asia/Amman", zone);
        Assert.True(slots["09:30"]);
        Assert.False(slots["10:00"]);
        Assert.False(slots["10:30"]);
        Assert.True(slots["11:00"]);
        Assert.False(slots["14:00"]); // overlaps 14:15 to 14:45
        Assert.False(slots["14:30"]);
        Assert.True(slots["15:00"]);
        Assert.True(slots["16:00"]); // cancelled
        Assert.True(slots["18:00"]); // archived
        Assert.True(slots["20:00"]); // an all-day project occupies no time

        var (_, hour) = await AvailabilityAsync(visitor, day, 60, ct);
        Assert.True(hour["09:00"]);
        Assert.False(hour["09:30"]);

        var (_, after) = await AvailabilityAsync(visitor, nextDay, 30, ct);
        Assert.False(after["00:00"]);
        Assert.False(after["00:30"]);
        Assert.True(after["01:00"]);

        using var blocked = await PostBookingAsync(visitor, day, "10:00", 30, ct);
        Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);
        Assert.Equal("ASQ-SLOT-UNAVAILABLE", await ProblemTitleAsync(blocked, ct));
        using var partial = await PostBookingAsync(visitor, day, "13:30", 60, ct);
        Assert.Equal(HttpStatusCode.Conflict, partial.StatusCode);
        using var free = await PostBookingAsync(visitor, day, "11:00", 30, ct);
        Assert.Equal(HttpStatusCode.Created, free.StatusCode);
    }

    [Fact]
    public async Task A_day_filled_by_a_calendar_meeting_is_not_an_available_date()
    {
        var ct = TestContext.Current.CancellationToken;
        using var host = FixedClockHost();
        using var visitor = host.CreateClient();
        var busyDay = Today.AddDays(2);

        await AddCalendarEntriesAsync(host, creator =>
        [
            Timed(creator, CalendarEntryTypes.ClientMeeting, Local(busyDay, 0, 0), Local(busyDay.AddDays(1), 0, 0)),
        ], ct);

        var dates = await AvailableDatesAsync(visitor, Today, Today.AddDays(9), 30, ct);
        Assert.DoesNotContain(busyDay, dates);
        Assert.Contains(Today.AddDays(1), dates);
        Assert.Contains(Today.AddDays(6), dates);
        Assert.DoesNotContain(Today.AddDays(7), dates); // past the 7 day horizon
    }

    [Fact]
    public async Task A_booking_beyond_the_horizon_is_rejected_even_though_it_is_inside_a_window()
    {
        var ct = TestContext.Current.CancellationToken;
        using var host = FixedClockHost();
        using var visitor = host.CreateClient();

        using var beyond = await PostBookingAsync(visitor, Today.AddDays(7), "10:00", 30, ct);
        Assert.Equal(HttpStatusCode.BadRequest, beyond.StatusCode);
        Assert.Equal("ASQ-VALIDATION", await ProblemTitleAsync(beyond, ct));

        using var lastDay = await PostBookingAsync(visitor, Today.AddDays(6), "10:00", 30, ct);
        Assert.Equal(HttpStatusCode.Created, lastDay.StatusCode);
    }

    // ---- helpers ------------------------------------------------------------------------------------------------

    private WebApplicationFactory<Program> FixedClockHost() =>
        factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, configuration) =>
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["TestIntake:MeetingBookings"] = "true",
                    ["TestIntake:BookingHorizonDays"] = "7",
                }));
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<TimeProvider>();
                services.AddSingleton<TimeProvider>(new FixedTimeProvider(Now));
            });
        });

    /// <summary>An Amman wall-clock time as the UTC instant PostgreSQL <c>timestamptz</c> accepts.</summary>
    private static DateTimeOffset Local(DateOnly date, int hour, int minute) =>
        new DateTimeOffset(date.ToDateTime(new TimeOnly(hour, minute)), Amman).ToUniversalTime();

    private static async Task AddCalendarEntriesAsync(
        WebApplicationFactory<Program> host,
        Func<Guid, CalendarEntry[]> entries,
        CancellationToken ct)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        var now = DateTimeOffset.UtcNow;
        var creator = new Employee
        {
            Id = Guid.NewGuid(),
            EmployeeNumber = Guid.NewGuid().ToString("N")[..8],
            Username = $"test-{Guid.NewGuid():N}",
            DisplayName = "Calendar Blocking Tester",
            WorkEmail = $"{Guid.NewGuid():N}@example.test",
            EmploymentStatus = EmploymentStatus.Active,
            HiredAt = now,
            ActivatedAt = now,
            CreatedAt = now,
            UpdatedAt = now,
            RowVersion = Guid.NewGuid(),
        };
        database.Employees.Add(creator);
        database.CalendarEntries.AddRange(entries(creator.Id));
        await database.SaveChangesAsync(ct);
    }

    private static CalendarEntry Timed(
        Guid creatorId,
        string type,
        DateTimeOffset startsAt,
        DateTimeOffset endsAt,
        string status = CalendarEntryStatuses.Scheduled)
    {
        var createdAt = Now.AddDays(-1);
        var cancelled = status == CalendarEntryStatuses.Cancelled;
        var archived = status == CalendarEntryStatuses.Archived;
        return new CalendarEntry(
            Guid.NewGuid(),
            type,
            "Internal meeting",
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
        var createdAt = Now.AddDays(-1);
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

    private static async Task<HttpResponseMessage> PostBookingAsync(
        HttpClient client,
        DateOnly day,
        string time,
        int minutes,
        CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, Bookings)
        {
            Content = JsonContent.Create(new
            {
                requesterName = "Grace Hopper",
                email = "grace@example.com",
                topic = "Calendar blocking test",
                meetingType = "general",
                durationMinutes = minutes,
                scheduledDate = day.ToString("yyyy-MM-dd"),
                startTime = time,
                privacyConsent = true,
            }),
        };
        request.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString("D"));
        request.Headers.TryAddWithoutValidation("X-ASQ-Turnstile-Token", "functional-test-token");
        return await client.SendAsync(request, ct);
    }

    private static async Task<(string? TimeZoneId, Dictionary<string, bool> Slots)> AvailabilityAsync(
        HttpClient client,
        DateOnly day,
        int minutes,
        CancellationToken ct)
    {
        using var response = await client.GetAsync(
            $"{Bookings}/availability?date={day:yyyy-MM-dd}&durationMinutes={minutes}",
            ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        var slots = document.RootElement.GetProperty("slots").EnumerateArray().ToDictionary(
            slot => slot.GetProperty("startTime").GetString()!,
            slot => slot.GetProperty("available").GetBoolean());
        return (document.RootElement.GetProperty("timeZoneId").GetString(), slots);
    }

    private static async Task<DateOnly[]> AvailableDatesAsync(
        HttpClient client,
        DateOnly from,
        DateOnly to,
        int minutes,
        CancellationToken ct)
    {
        using var response = await client.GetAsync(
            $"{Bookings}/available-dates?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}&durationMinutes={minutes}",
            ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        return document.RootElement.GetProperty("dates").EnumerateArray()
            .Select(date => DateOnly.ParseExact(date.GetString()!, "yyyy-MM-dd"))
            .ToArray();
    }

    private static async Task<string?> ProblemTitleAsync(HttpResponseMessage response, CancellationToken ct)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        return document.RootElement.GetProperty("title").GetString();
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
