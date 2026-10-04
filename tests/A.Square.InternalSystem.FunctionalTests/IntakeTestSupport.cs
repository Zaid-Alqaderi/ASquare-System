using Microsoft.Extensions.Configuration;
using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Website.Content.Domain;
using A.Square.InternalSystem.Website.Submissions.Infrastructure.Settings;

namespace A.Square.InternalSystem.FunctionalTests;

/// <summary>
/// Test stand-in for the runtime intake gate. Most functional tests only need a channel open or closed for one host, so
/// they set <c>TestIntake:Careers|ServiceRequests|MeetingBookings</c> (default closed) and get a schedule that is always
/// open, with a 90 day booking horizon unless <c>TestIntake:BookingHorizonDays</c> says otherwise. Tests of the real behaviour (settings row, availability window) set <c>TestIntake:UseDatabase=true</c> to run
/// the production <see cref="WebsiteIntakeGate"/> against the container database instead.
/// </summary>
internal sealed class ConfigurationIntakeGate(IConfiguration configuration, IInternalSystemDbSession dbContext)
    : IWebsiteIntakeGate
{
    private const string AlwaysOpenWindows =
        """[{"dayOfWeek":0,"start":"00:00","end":"23:59"},{"dayOfWeek":1,"start":"00:00","end":"23:59"},{"dayOfWeek":2,"start":"00:00","end":"23:59"},{"dayOfWeek":3,"start":"00:00","end":"23:59"},{"dayOfWeek":4,"start":"00:00","end":"23:59"},{"dayOfWeek":5,"start":"00:00","end":"23:59"},{"dayOfWeek":6,"start":"00:00","end":"23:59"}]""";

    public Task<IntakeSnapshot> LoadAsync(CancellationToken cancellationToken)
    {
        if (string.Equals(configuration["TestIntake:UseDatabase"], "true", StringComparison.OrdinalIgnoreCase))
        {
            return new WebsiteIntakeGate(dbContext).LoadAsync(cancellationToken);
        }

        return Task.FromResult(new IntakeSnapshot(
            Flag("TestIntake:Careers"),
            Flag("TestIntake:ServiceRequests"),
            Flag("TestIntake:MeetingBookings"),
            AvailabilitySchedule.From("Asia/Amman", AlwaysOpenWindows, BookingHorizonDays())));
    }

    /// <summary><c>TestIntake:BookingHorizonDays</c>, else the widest horizon so fixed future test dates stay bookable.</summary>
    private int BookingHorizonDays() =>
        int.TryParse(configuration["TestIntake:BookingHorizonDays"], out var days)
            ? days
            : AvailabilitySchedule.MaxBookingHorizonDays;

    private bool Flag(string key) => string.Equals(configuration[key], "true", StringComparison.OrdinalIgnoreCase);
}
