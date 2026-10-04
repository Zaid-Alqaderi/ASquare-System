using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using A.Square.InternalSystem.Persistence;
using A.Square.InternalSystem.Website.Submissions.Domain;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.InternalSystem.FunctionalTests;

[Collection(HostCollection.Name)]
public sealed class MeetingBookingAcceptApiTests(InternalSystemWebApplicationFactory factory)
{
    [Fact]
    public async Task Accepts_standalone_meeting_with_seeded_public_meeting_type_fk()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await factory.EnsureWebsiteContentSeedAsync(cancellationToken);

        using var enabledFactory = factory.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, configuration) =>
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["TestIntake:MeetingBookings"] = "true",
                })));

        using var client = enabledFactory.CreateClient();
        var idempotencyKey = Guid.NewGuid();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/meeting-bookings")
        {
            Content = JsonContent.Create(new
            {
                requesterName = "Ada Lovelace",
                email = "ada@example.com",
                topic = "Partnership discussion",
                notes = "Prefer mornings",
                meetingType = MeetingBookingMeetingTypes.Partnership,
                durationMinutes = 30,
                scheduledDate = NextWeekday(DayOfWeek.Thursday).ToString("yyyy-MM-dd"),
                startTime = "10:00",
                privacyConsent = true,
            }),
        };
        request.Headers.TryAddWithoutValidation("Idempotency-Key", idempotencyKey.ToString("D"));
        request.Headers.TryAddWithoutValidation("X-ASQ-Turnstile-Token", "functional-test-token");

        using var response = await client.SendAsync(request, cancellationToken);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        var referenceCode = document.RootElement.GetProperty("referenceCode").GetString();
        Assert.False(string.IsNullOrWhiteSpace(referenceCode));

        await using var scope = enabledFactory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        var booking = await db.Set<MeetingBooking>()
            .AsNoTracking()
            .SingleAsync(row => row.ReferenceCode == referenceCode, cancellationToken);
        Assert.Equal(MeetingTypeSeedIds.Partnership, booking.MeetingTypeId);
        Assert.Null(booking.ServiceRequestId);
        Assert.Equal(1, await db.Set<NotificationOutbox>()
            .CountAsync(
                row =>
                    row.AggregateId == booking.Id
                    && row.NotificationType == NotificationTypes.MeetingBookingReceipt,
                cancellationToken));
    }

    /// <summary>A future date at least a week out, so the test never trips the "must be in the future" rule.</summary>
    internal static DateOnly NextWeekday(DayOfWeek day)
    {
        var date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(7);
        while (date.DayOfWeek != day)
        {
            date = date.AddDays(1);
        }

        return date;
    }
}
