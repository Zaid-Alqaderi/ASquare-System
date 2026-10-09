using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using A.Square.InternalSystem.Identity.Application;
using A.Square.InternalSystem.Identity.Application.MachineClients.AuthenticateMachineClient;
using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence;
using A.Square.InternalSystem.Turnstile;
using A.Square.InternalSystem.Website.Content.Domain;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace A.Square.InternalSystem.FunctionalTests;

/// <summary>
/// The Main Website control panel end to end against a real PostgreSQL container: runtime intake gates (no restart),
/// the global availability window, the double-booking guard, Turnstile and rate limiting on meetings, and the API-client
/// credential rotation. Uses the production intake gate (<c>TestIntake:UseDatabase</c>).
/// </summary>
[Collection(HostCollection.Name)]
public sealed class WebsiteMainPanelApiTests(InternalSystemWebApplicationFactory factory)
{
    private const string Settings = "/api/internal/v1/website/settings";
    private const string Bookings = "/api/v1/meeting-bookings";

    /// <summary>Booking tests use dates weeks ahead so they never collide; the horizon is enforced on writes (D-043).</summary>
    private const int WideHorizon = AvailabilitySchedule.MaxBookingHorizonDays;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private static readonly object[] WeekdayWindows =
    [
        new { dayOfWeek = 1, start = "09:00", end = "17:00" },
        new { dayOfWeek = 2, start = "09:00", end = "17:00" },
        new { dayOfWeek = 3, start = "09:00", end = "17:00" },
        new { dayOfWeek = 4, start = "09:00", end = "17:00" },
        new { dayOfWeek = 5, start = "09:00", end = "17:00" },
    ];

    [Fact]
    public async Task Panel_endpoints_require_a_signed_in_employee()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(Settings, ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/internal/v1/website/api-client", ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsync("/api/internal/v1/website/api-client/rotate", null, ct)).StatusCode);
    }

    [Fact]
    public async Task Toggling_meetings_off_blocks_a_booking_at_once_and_on_reopens_it_without_a_restart()
    {
        var ct = TestContext.Current.CancellationToken;
        using var host = DatabaseGateHost();
        using var admin = await AdminClientAsync(host);
        using var visitor = host.CreateClient();
        var day = Thursday(weeksAhead: 1);

        await PutSettingsAsync(admin, meetings: true, bookingHorizonDays: WideHorizon);
        Assert.Equal(HttpStatusCode.Created, (await PostBookingAsync(visitor, day, "10:00", 30, ct)).StatusCode);

        await PutSettingsAsync(admin, meetings: false, bookingHorizonDays: WideHorizon);
        using var closed = await PostBookingAsync(visitor, day, "12:00", 30, ct);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, closed.StatusCode);
        Assert.Equal("ASQ-DEPENDENCY-UNAVAILABLE", await ProblemTitleAsync(closed, ct));

        await PutSettingsAsync(admin, meetings: true, bookingHorizonDays: WideHorizon);
        Assert.Equal(HttpStatusCode.Created, (await PostBookingAsync(visitor, day, "12:00", 30, ct)).StatusCode);
    }

    [Fact]
    public async Task A_booking_outside_the_global_window_is_rejected()
    {
        var ct = TestContext.Current.CancellationToken;
        using var host = DatabaseGateHost();
        using var admin = await AdminClientAsync(host);
        using var visitor = host.CreateClient();
        await PutSettingsAsync(admin, meetings: true, bookingHorizonDays: WideHorizon);
        var thursday = Thursday(weeksAhead: 2);
        var saturday = thursday.AddDays(2);

        foreach (var (date, time) in new[] { (saturday, "10:00"), (thursday, "08:00"), (thursday, "16:45"), (thursday, "17:00") })
        {
            using var response = await PostBookingAsync(visitor, date, time, 30, ct);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal("ASQ-VALIDATION", await ProblemTitleAsync(response, ct));
        }

        // A 60 minute meeting must fit entirely: 16:30 + 60 runs past 17:00.
        Assert.Equal(HttpStatusCode.BadRequest, (await PostBookingAsync(visitor, thursday, "16:30", 60, ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await PostBookingAsync(visitor, thursday, "16:30", 30, ct)).StatusCode);
    }

    [Fact]
    public async Task A_booking_in_the_past_is_rejected()
    {
        var ct = TestContext.Current.CancellationToken;
        using var host = DatabaseGateHost();
        using var admin = await AdminClientAsync(host);
        using var visitor = host.CreateClient();
        await PutSettingsAsync(admin, meetings: true, bookingHorizonDays: WideHorizon);

        var pastThursday = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-14);
        while (pastThursday.DayOfWeek != DayOfWeek.Thursday)
        {
            pastThursday = pastThursday.AddDays(-1);
        }

        Assert.Equal(HttpStatusCode.BadRequest, (await PostBookingAsync(visitor, pastThursday, "10:00", 30, ct)).StatusCode);
    }

    [Fact]
    public async Task Overlapping_bookings_are_rejected_and_adjacent_ones_are_not()
    {
        var ct = TestContext.Current.CancellationToken;
        using var host = DatabaseGateHost();
        using var admin = await AdminClientAsync(host);
        using var visitor = host.CreateClient();
        await PutSettingsAsync(admin, meetings: true, bookingHorizonDays: WideHorizon);
        var day = Thursday(weeksAhead: 3);

        Assert.Equal(HttpStatusCode.Created, (await PostBookingAsync(visitor, day, "10:00", 60, ct)).StatusCode);

        foreach (var (time, minutes) in new[] { ("10:00", 30), ("10:30", 30), ("09:30", 60) })
        {
            using var response = await PostBookingAsync(visitor, day, time, minutes, ct);
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            Assert.Equal("ASQ-SLOT-UNAVAILABLE", await ProblemTitleAsync(response, ct));
        }

        Assert.Equal(HttpStatusCode.Created, (await PostBookingAsync(visitor, day, "11:00", 30, ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await PostBookingAsync(visitor, day, "09:00", 60, ct)).StatusCode);
    }

    [Fact]
    public async Task Concurrent_bookings_for_one_slot_let_exactly_one_win()
    {
        var ct = TestContext.Current.CancellationToken;
        using var host = DatabaseGateHost();
        using var admin = await AdminClientAsync(host);
        await PutSettingsAsync(admin, meetings: true, bookingHorizonDays: WideHorizon);
        var day = Thursday(weeksAhead: 4);

        var attempts = Enumerable.Range(0, 6).Select(async _ =>
        {
            using var visitor = host.CreateClient();
            using var response = await PostBookingAsync(visitor, day, "14:00", 30, ct);
            return response.StatusCode;
        });
        var statuses = await Task.WhenAll(attempts);

        Assert.Equal(1, statuses.Count(status => status == HttpStatusCode.Created));
        Assert.All(statuses.Where(status => status != HttpStatusCode.Created), status => Assert.Equal(HttpStatusCode.Conflict, status));
    }

    [Fact]
    public async Task Availability_reflects_the_window_the_bookings_and_the_meetings_gate()
    {
        var ct = TestContext.Current.CancellationToken;
        using var host = DatabaseGateHost();
        using var admin = await AdminClientAsync(host);
        using var visitor = host.CreateClient();
        await PutSettingsAsync(admin, meetings: true, windows: EveryDay("09:00", "17:00"));
        var day = InHorizon();

        Assert.Equal(HttpStatusCode.Created, (await PostBookingAsync(visitor, day, "10:00", 60, ct)).StatusCode);

        var slots = await AvailabilityAsync(visitor, day, 30, ct);
        Assert.Equal(16, slots.Count); // 09:00 to 16:30 in 30 minute steps
        Assert.False(slots["10:00"]);
        Assert.False(slots["10:30"]);
        Assert.True(slots["09:30"]);
        Assert.True(slots["11:00"]);

        // A 60 minute meeting starting at 09:30 would run into the 10:00 booking.
        var hour = await AvailabilityAsync(visitor, day, 60, ct);
        Assert.False(hour["09:30"]);
        Assert.True(hour["11:00"]);

        Assert.Empty(await AvailabilityAsync(visitor, day.AddDays(AvailabilitySchedule.DefaultBookingHorizonDays), 30, ct)); // beyond the coming week

        await PutSettingsAsync(admin, meetings: true, windows: [new { dayOfWeek = (int)day.AddDays(1).DayOfWeek, start = "09:00", end = "17:00" }]);
        Assert.Empty(await AvailabilityAsync(visitor, day, 30, ct)); // its weekday has no window

        await PutSettingsAsync(admin, meetings: false, windows: EveryDay("09:00", "17:00"));
        Assert.All((await AvailabilityAsync(visitor, day, 30, ct)).Values, available => Assert.False(available));

        using var bad = await visitor.GetAsync($"{Bookings}/availability?date=nope&durationMinutes=30", ct);
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        using var badDuration = await visitor.GetAsync($"{Bookings}/availability?date={day:yyyy-MM-dd}&durationMinutes=45", ct);
        Assert.Equal(HttpStatusCode.BadRequest, badDuration.StatusCode);
    }

    [Fact]
    public async Task Available_dates_list_only_open_days_with_a_free_slot()
    {
        var ct = TestContext.Current.CancellationToken;
        using var host = DatabaseGateHost();
        using var admin = await AdminClientAsync(host);
        using var visitor = host.CreateClient();
        var day = InHorizon().AddDays(1);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var from = today.AddDays(-3);
        var to = today.AddDays(20);

        // One weekday only, one hour long: a single 60 minute booking fills it, and next week's same weekday is past the horizon.
        await PutSettingsAsync(admin, meetings: true, windows: [new { dayOfWeek = (int)day.DayOfWeek, start = "09:00", end = "10:00" }]);
        Assert.Equal([day], await AvailableDatesAsync(visitor, from, to, 60, ct));
        Assert.Equal(HttpStatusCode.Created, (await PostBookingAsync(visitor, day, "09:00", 60, ct)).StatusCode);
        Assert.Empty(await AvailableDatesAsync(visitor, from, to, 60, ct));

        await PutSettingsAsync(admin, meetings: true, windows: EveryDay("09:00", "17:00"));
        var open = await AvailableDatesAsync(visitor, from, to, 30, ct);
        Assert.Contains(day, open); // 09:00 to 10:00 is taken, the rest of the day is free
        Assert.InRange(open.Length, AvailabilitySchedule.DefaultBookingHorizonDays - 2, AvailabilitySchedule.DefaultBookingHorizonDays);
        Assert.All(open, date => Assert.True(date < today.AddDays(AvailabilitySchedule.DefaultBookingHorizonDays + 1), $"{date} is past the horizon."));

        // The panel controls how far ahead the calendar reaches.
        await PutSettingsAsync(admin, meetings: true, windows: EveryDay("09:00", "17:00"), bookingHorizonDays: 14);
        Assert.Contains(today.AddDays(10), await AvailableDatesAsync(visitor, from, to, 30, ct));
        await PutSettingsAsync(admin, meetings: true, windows: EveryDay("09:00", "17:00"), bookingHorizonDays: 2);
        Assert.All(await AvailableDatesAsync(visitor, from, to, 30, ct), date => Assert.True(date <= today.AddDays(2)));

        Assert.Empty(await AvailableDatesAsync(visitor, today.AddDays(-20), today.AddDays(-2), 30, ct)); // past days

        await PutSettingsAsync(admin, meetings: false, bookingHorizonDays: WideHorizon);
        Assert.Empty(await AvailableDatesAsync(visitor, from, to, 30, ct));

        foreach (var query in new[]
                 {
                     $"from=nope&to={to:yyyy-MM-dd}&durationMinutes=30",
                     $"from={to:yyyy-MM-dd}&to={from:yyyy-MM-dd}&durationMinutes=30",
                     $"from={from:yyyy-MM-dd}&to={from.AddDays(90):yyyy-MM-dd}&durationMinutes=30",
                     $"from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}&durationMinutes=45",
                 })
        {
            using var bad = await visitor.GetAsync($"{Bookings}/available-dates?{query}", ct);
            Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        }
    }

    [Fact]
    public async Task Meeting_bookings_require_a_valid_turnstile_token()
    {
        var ct = TestContext.Current.CancellationToken;
        using var host = DatabaseGateHost();
        using var admin = await AdminClientAsync(host);
        await PutSettingsAsync(admin, meetings: true, bookingHorizonDays: WideHorizon);
        using var visitor = host.CreateClient();
        var day = Thursday(weeksAhead: 6);

        using var missing = await PostBookingAsync(visitor, day, "10:00", 30, ct, turnstileToken: null);
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);

        foreach (var (outcome, status) in new[]
                 {
                     (TurnstileVerificationOutcome.Invalid, HttpStatusCode.BadRequest),
                     (TurnstileVerificationOutcome.Unavailable, HttpStatusCode.ServiceUnavailable),
                 })
        {
            using var rejecting = host.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            {
                services.RemoveAll<ITurnstileVerifier>();
                services.AddSingleton<ITurnstileVerifier>(new FixedTurnstileVerifier(outcome));
            }));
            using var client = rejecting.CreateClient();
            using var response = await PostBookingAsync(client, day, "10:00", 30, ct);
            Assert.Equal(status, response.StatusCode);
        }
    }

    [Fact]
    public async Task Public_intake_is_rate_limited_per_visitor()
    {
        var ct = TestContext.Current.CancellationToken;
        using var host = factory.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["TestIntake:MeetingBookings"] = "true",
                ["Submissions:RateLimiting:PermitLimit"] = "2",
                ["Submissions:RateLimiting:WindowSeconds"] = "60",
            })));
        var day = Thursday(weeksAhead: 7);

        using var visitor = host.CreateClient();
        visitor.DefaultRequestHeaders.Add("X-ASQ-Client-IP", "203.0.113.10");
        await PostBookingAsync(visitor, day, "09:00", 30, ct);
        await PostBookingAsync(visitor, day, "09:30", 30, ct);
        using var limited = await PostBookingAsync(visitor, day, "10:00", 30, ct);
        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.True(limited.Headers.RetryAfter is not null);

        // Another visitor (as forwarded by the BFF) has its own budget.
        using var other = host.CreateClient();
        other.DefaultRequestHeaders.Add("X-ASQ-Client-IP", "203.0.113.11");
        Assert.NotEqual(HttpStatusCode.TooManyRequests, (await PostBookingAsync(other, day, "10:00", 30, ct)).StatusCode);
    }

    [Fact]
    public async Task Careers_and_service_intake_follow_the_global_window_as_an_additional_gate()
    {
        var ct = TestContext.Current.CancellationToken;
        using var host = DatabaseGateHost();
        using var admin = await AdminClientAsync(host);
        using var visitor = host.CreateClient();

        await PutSettingsAsync(admin, submissions: true, careers: true, windows: []);
        using var closedSettings = await visitor.GetAsync("/api/v1/submission-settings", ct);
        using var closedJson = JsonDocument.Parse(await closedSettings.Content.ReadAsStringAsync(ct));
        var careers = closedJson.RootElement.GetProperty("careerApplications");
        Assert.False(careers.GetProperty("enabled").GetBoolean());
        Assert.Equal("outside-hours", careers.GetProperty("closedReason").GetString());

        using var serviceRequest = await visitor.PostAsync("/api/v1/service-requests", new MultipartFormDataContent(), ct);
        // Rejected by the header check before reaching the gate is fine for an empty body; the gate itself is asserted below.
        Assert.NotEqual(HttpStatusCode.Created, serviceRequest.StatusCode);

        var everyDay = Enumerable.Range(0, 7).Select(day => (object)new { dayOfWeek = day, start = "00:00", end = "23:59" }).ToArray();
        await PutSettingsAsync(admin, submissions: true, careers: true, windows: everyDay);
        using var openSettings = await visitor.GetAsync("/api/v1/submission-settings", ct);
        using var openJson = JsonDocument.Parse(await openSettings.Content.ReadAsStringAsync(ct));
        Assert.True(openJson.RootElement.GetProperty("careerApplications").GetProperty("enabled").GetBoolean());
        Assert.True(openJson.RootElement.GetProperty("serviceRequests").GetProperty("enabled").GetBoolean());

        // The global schedule is published with the meeting settings so the public calendar can enable the right weekdays.
        var availability = openJson.RootElement.GetProperty("meetingBookings").GetProperty("availability");
        Assert.Equal("Asia/Amman", availability.GetProperty("timeZoneId").GetString());
        Assert.Equal(7, availability.GetProperty("windows").GetArrayLength());

        await PutSettingsAsync(admin, submissions: false, careers: false, windows: everyDay);
        using var offSettings = await visitor.GetAsync("/api/v1/submission-settings", ct);
        using var offJson = JsonDocument.Parse(await offSettings.Content.ReadAsStringAsync(ct));
        Assert.Equal("disabled", offJson.RootElement.GetProperty("serviceRequests").GetProperty("closedReason").GetString());
    }

    [Fact]
    public async Task Settings_are_validated_versioned_and_published_publicly()
    {
        var ct = TestContext.Current.CancellationToken;
        using var host = DatabaseGateHost();
        using var admin = await AdminClientAsync(host);
        using var visitor = host.CreateClient();

        var current = await GetSettingsAsync(admin);
        var version = current.GetProperty("rowVersion").GetGuid();

        using var badZone = await admin.PutAsJsonAsync(Settings, Body(version, timeZone: "Mars/Olympus"), ct);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, badZone.StatusCode);
        using var badUrl = await admin.PutAsJsonAsync(Settings, Body(version, logoUrl: "javascript:alert(1)"), ct);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, badUrl.StatusCode);
        using var overlap = await admin.PutAsJsonAsync(Settings, Body(version, windows: new object[]
        {
            new { dayOfWeek = 1, start = "09:00", end = "12:00" },
            new { dayOfWeek = 1, start = "11:00", end = "13:00" },
        }), ct);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, overlap.StatusCode);
        using var badHorizon = await admin.PutAsJsonAsync(Settings, Body(version, bookingHorizonDays: 0), ct);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, badHorizon.StatusCode);

        using var saved = await admin.PutAsJsonAsync(Settings, Body(
            version,
            description: "  A Square, student-driven.  ",
            maintenance: true,
            robots: false,
            analyticsId: "G-TEST123",
            logoUrl: "/brand/logo.svg",
            social: new Dictionary<string, string> { ["Instagram"] = "https://instagram.com/asquare" }), ct);
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        using var savedJson = JsonDocument.Parse(await saved.Content.ReadAsStringAsync(ct));
        Assert.NotEqual(version, savedJson.RootElement.GetProperty("rowVersion").GetGuid());
        Assert.Equal("A Square, student-driven.", savedJson.RootElement.GetProperty("metadataDescription").GetString());
        Assert.Equal("https://instagram.com/asquare", savedJson.RootElement.GetProperty("socialLinks").GetProperty("instagram").GetString());

        // Saving again with the old version is refused, and the refusal carries the current values.
        using var stale = await admin.PutAsJsonAsync(Settings, Body(version, maintenance: false), ct);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);

        using var publicResponse = await visitor.GetAsync("/api/v1/site-settings", ct);
        Assert.Equal(HttpStatusCode.OK, publicResponse.StatusCode);
        using var publicJson = JsonDocument.Parse(await publicResponse.Content.ReadAsStringAsync(ct));
        var root = publicJson.RootElement;
        Assert.True(root.GetProperty("maintenanceMode").GetBoolean());
        Assert.False(root.GetProperty("robotsIndexingEnabled").GetBoolean());
        Assert.Equal("G-TEST123", root.GetProperty("analyticsId").GetString());
        Assert.Equal("/brand/logo.svg", root.GetProperty("logoUrl").GetString());
        Assert.False(root.TryGetProperty("cmsVersionLink", out _), "There is no CMS link setting any more.");
        Assert.False(root.TryGetProperty("allowMeetings", out _), "Intake gates are published by submission-settings only.");
    }

    [Fact]
    public async Task The_api_client_can_be_rotated_with_overlap_and_never_exposes_a_stored_secret()
    {
        var ct = TestContext.Current.CancellationToken;
        using var host = DatabaseGateHost();
        using var admin = await AdminClientAsync(host);
        const string path = "/api/internal/v1/website/api-client";

        using var initial = await admin.GetAsync(path, ct);
        Assert.Equal(HttpStatusCode.OK, initial.StatusCode);
        var initialText = await initial.Content.ReadAsStringAsync(ct);
        using var initialJson = JsonDocument.Parse(initialText);
        Assert.Equal("main-website-api", initialJson.RootElement.GetProperty("clientId").GetString());
        Assert.Equal("Active", initialJson.RootElement.GetProperty("status").GetString());
        Assert.DoesNotContain("secret", initialText, StringComparison.OrdinalIgnoreCase);

        using var first = await admin.PostAsync($"{path}/rotate", null, ct);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        using var firstJson = JsonDocument.Parse(await first.Content.ReadAsStringAsync(ct));
        var firstSecret = firstJson.RootElement.GetProperty("secret").GetString();
        Assert.False(string.IsNullOrWhiteSpace(firstSecret));

        using var second = await admin.PostAsync($"{path}/rotate", null, ct);
        using var secondJson = JsonDocument.Parse(await second.Content.ReadAsStringAsync(ct));
        var secondSecret = secondJson.RootElement.GetProperty("secret").GetString();
        Assert.NotEqual(firstSecret, secondSecret);
        var activeAfterSecond = secondJson.RootElement.GetProperty("client").GetProperty("activeCredentialCount").GetInt32();
        Assert.True(activeAfterSecond >= 2, "Rotation keeps the previous credential valid until it is revoked.");

        // Both secrets authenticate during the overlap, so the BFF is not cut off before it has the new one.
        Assert.True(await AuthenticatesAsync(host, firstSecret!));
        Assert.True(await AuthenticatesAsync(host, secondSecret!));

        using var revoked = await admin.PostAsync($"{path}/revoke-previous", null, ct);
        var revokedText = await revoked.Content.ReadAsStringAsync(ct);
        Assert.Equal(HttpStatusCode.OK, revoked.StatusCode);
        Assert.DoesNotContain("secret", revokedText, StringComparison.OrdinalIgnoreCase);
        using var revokedJson = JsonDocument.Parse(revokedText);
        Assert.Equal(1, revokedJson.RootElement.GetProperty("activeCredentialCount").GetInt32());

        Assert.False(await AuthenticatesAsync(host, firstSecret!));
        Assert.True(await AuthenticatesAsync(host, secondSecret!));
    }

    // ---- helpers ------------------------------------------------------------------------------------------------

    private WebApplicationFactory<Program> DatabaseGateHost() =>
        factory.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["TestIntake:UseDatabase"] = "true" })));

    /// <summary>Two days from now (UTC): inside the business zone's coming week whatever its offset.</summary>
    private static DateOnly InHorizon() => DateOnly.FromDateTime(DateTime.UtcNow).AddDays(2);

    private static object[] EveryDay(string start, string end) =>
        Enumerable.Range(0, 7).Select(day => (object)new { dayOfWeek = day, start, end }).ToArray();

    private static DateOnly Thursday(int weeksAhead) =>
        MeetingBookingAcceptApiTests.NextWeekday(DayOfWeek.Thursday).AddDays(7 * weeksAhead);

    private static async Task<HttpResponseMessage> PostBookingAsync(
        HttpClient client,
        DateOnly day,
        string time,
        int minutes,
        CancellationToken ct,
        string? turnstileToken = "functional-test-token")
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, Bookings)
        {
            Content = JsonContent.Create(new
            {
                requesterName = "Ada Lovelace",
                email = "ada@example.com",
                topic = "Panel test",
                meetingType = "general",
                durationMinutes = minutes,
                scheduledDate = day.ToString("yyyy-MM-dd"),
                startTime = time,
                privacyConsent = true,
            }),
        };
        request.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString("D"));
        if (turnstileToken is not null)
        {
            request.Headers.TryAddWithoutValidation("X-ASQ-Turnstile-Token", turnstileToken);
        }

        return await client.SendAsync(request, ct);
    }

    private static async Task<Dictionary<string, bool>> AvailabilityAsync(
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
        return document.RootElement.GetProperty("slots").EnumerateArray().ToDictionary(
            slot => slot.GetProperty("startTime").GetString()!,
            slot => slot.GetProperty("available").GetBoolean());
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

    private static object Body(
        Guid version,
        string? description = null,
        bool submissions = false,
        bool meetings = false,
        bool careers = false,
        bool maintenance = false,
        bool robots = true,
        string? analyticsId = null,
        string? logoUrl = null,
        Dictionary<string, string>? social = null,
        string timeZone = "Asia/Amman",
        object[]? windows = null,
        int bookingHorizonDays = AvailabilitySchedule.DefaultBookingHorizonDays) =>
        new
        {
            metadataDescription = description,
            allowSubmissions = submissions,
            allowMeetings = meetings,
            allowCareers = careers,
            maintenanceMode = maintenance,
            socialLinks = social ?? new Dictionary<string, string>(),
            analyticsId,
            robotsIndexingEnabled = robots,
            logoUrl,
            faviconUrl = (string?)null,
            timeZoneId = timeZone,
            availabilityWindows = windows ?? WeekdayWindows,
            bookingHorizonDays,
            expectedRowVersion = version,
        };

    private static async Task<JsonElement> GetSettingsAsync(HttpClient admin)
    {
        using var response = await admin.GetAsync(Settings, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).RootElement.Clone();
    }

    /// <summary>Saves the settings the way the panel does: read the row, then PUT every field back with its version.</summary>
    private static async Task PutSettingsAsync(
        HttpClient admin,
        bool submissions = false,
        bool meetings = false,
        bool careers = false,
        object[]? windows = null,
        int bookingHorizonDays = AvailabilitySchedule.DefaultBookingHorizonDays)
    {
        var current = await GetSettingsAsync(admin);
        using var response = await admin.PutAsJsonAsync(
            Settings,
            Body(
                current.GetProperty("rowVersion").GetGuid(),
                submissions: submissions,
                meetings: meetings,
                careers: careers,
                windows: windows,
                bookingHorizonDays: bookingHorizonDays),
            TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static async Task<bool> AuthenticatesAsync(WebApplicationFactory<Program> host, string secret)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var authenticate = scope.ServiceProvider.GetRequiredService<IAuthenticateMachineClient>();
        var result = await authenticate.ExecuteAsync(
            new AuthenticateMachineClientCommand("main-website-api", secret),
            TestContext.Current.CancellationToken);
        return result.Succeeded;
    }

    private async Task<HttpClient> AdminClientAsync(WebApplicationFactory<Program> host)
    {
        await factory.EnsureIdentitySeedAsync(TestContext.Current.CancellationToken);
        // Tokens are signed per host, so issue it from the host that will validate it.
        await using var scope = host.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        var issuer = scope.ServiceProvider.GetRequiredService<IHumanAccessTokenIssuer>();
        var now = DateTimeOffset.UtcNow;
        var employee = new Employee
        {
            Id = Guid.NewGuid(),
            EmployeeNumber = Guid.NewGuid().ToString("N")[..8],
            Username = $"test-{Guid.NewGuid():N}",
            DisplayName = "Website Panel Tester",
            WorkEmail = $"{Guid.NewGuid():N}@example.test",
            EmploymentStatus = EmploymentStatus.Active,
            HiredAt = now,
            ActivatedAt = now,
            CreatedAt = now,
            UpdatedAt = now,
            RowVersion = Guid.NewGuid(),
        };
        database.Employees.Add(employee);
        database.EmployeeIdentityLinks.Add(new EmployeeIdentityLink
        {
            Id = Guid.NewGuid(),
            EmployeeId = employee.Id,
            IdentityProvider = HumanAccess.TemporaryProvider,
            TenantId = null,
            SubjectId = employee.Id.ToString("D"),
            LinkedAt = now,
        });
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);

        var client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", issuer.Issue(employee.Id, now));
        return client;
    }

    private sealed class FixedTurnstileVerifier(TurnstileVerificationOutcome outcome) : ITurnstileVerifier
    {
        public Task<TurnstileVerificationOutcome> VerifyAsync(string token, string? remoteIp, CancellationToken cancellationToken) =>
            Task.FromResult(outcome);
    }
}
