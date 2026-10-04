using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Website.Content.Domain;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Website.Submissions.Infrastructure.Settings;

internal enum IntakeChannel
{
    Careers,
    ServiceRequests,
    MeetingBookings,
}

internal enum IntakeClosedReason
{
    Open,
    Disabled,
    OutsideHours,
}

/// <summary>
/// The Main Website intake settings as of this request: the three channel gates plus the one global schedule.
/// Read from the database on every request so a panel change applies at once, with no restart.
/// </summary>
internal sealed record IntakeSnapshot(
    bool AllowCareers,
    bool AllowServiceRequests,
    bool AllowMeetings,
    AvailabilitySchedule Schedule)
{
    /// <summary>Fail closed: no settings row means nothing is accepted.</summary>
    public static IntakeSnapshot Closed { get; } =
        new(false, false, false, AvailabilitySchedule.From(string.Empty, null));

    /// <summary>
    /// Whether a channel is taking submissions right now. Gated solely by its toggle; meetings are additionally
    /// constrained per requested slot against the schedule (see <see cref="MeetingSlotRules"/>), and careers/service
    /// requests are not otherwise tied to the schedule's business hours.
    /// </summary>
    public IntakeClosedReason Evaluate(IntakeChannel channel, DateTimeOffset now)
    {
        var allowed = channel switch
        {
            IntakeChannel.Careers => AllowCareers,
            IntakeChannel.ServiceRequests => AllowServiceRequests,
            _ => AllowMeetings,
        };
        return allowed ? IntakeClosedReason.Open : IntakeClosedReason.Disabled;
    }

    public static string? Code(IntakeClosedReason reason) => reason switch
    {
        IntakeClosedReason.Disabled => "disabled",
        IntakeClosedReason.OutsideHours => "outside-hours",
        _ => null,
    };
}

internal interface IWebsiteIntakeGate
{
    Task<IntakeSnapshot> LoadAsync(CancellationToken cancellationToken);
}

internal sealed class WebsiteIntakeGate(IInternalSystemDbSession dbContext) : IWebsiteIntakeGate
{
    public async Task<IntakeSnapshot> LoadAsync(CancellationToken cancellationToken)
    {
        var settings = await dbContext.Set<WebsiteSettings>()
            .AsNoTracking()
            .SingleOrDefaultAsync(row => row.SiteKey == WebsiteSettings.MainSiteKey, cancellationToken);
        return settings is null
            ? IntakeSnapshot.Closed
            : new IntakeSnapshot(
                settings.AllowCareers,
                settings.AllowSubmissions,
                settings.AllowMeetings,
                AvailabilitySchedule.From(
                    settings.TimeZoneId,
                    settings.AvailabilityWindowsJson,
                    settings.BookingHorizonDays));
    }
}
