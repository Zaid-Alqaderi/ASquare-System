using System.Globalization;
using A.Square.InternalSystem.Calendar.Application;
using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Website.Submissions.Application.MeetingBookings.GetMeetingAvailability;
using A.Square.InternalSystem.Website.Submissions.Domain;
using A.Square.InternalSystem.Website.Submissions.Infrastructure.Settings;

namespace A.Square.InternalSystem.Website.Submissions.Infrastructure.MeetingBookings;

internal sealed class GetMeetingAvailabilityHandler(
    IInternalSystemDbSession dbContext,
    IWebsiteIntakeGate intakeGate,
    ICalendarBusyTimeReader calendar,
    TimeProvider timeProvider) : IGetMeetingAvailability
{
    public async Task<GetMeetingAvailabilityResult> ExecuteAsync(
        string? date,
        string? durationMinutes,
        CancellationToken cancellationToken)
    {
        if (date is null
            || !DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
        {
            return Bad("date must be a valid YYYY-MM-dd date.");
        }

        if (durationMinutes is null
            || !int.TryParse(durationMinutes, NumberStyles.None, CultureInfo.InvariantCulture, out var duration)
            || !MeetingBookingDurations.All.Contains(duration))
        {
            return Bad("durationMinutes must be one of: 30, 60.");
        }

        var intake = await intakeGate.LoadAsync(cancellationToken);
        var now = timeProvider.GetUtcNow();
        var open = intake.Evaluate(IntakeChannel.MeetingBookings, now) == IntakeClosedReason.Open;
        var busy = open
            ? await MeetingSlotRules.BusyBetweenAsync(dbContext, calendar, intake.Schedule, day, day, cancellationToken)
            : [];

        var offered = intake.Schedule.IsWithinBookingHorizon(day, now)
            ? intake.Schedule.SlotStarts(day, duration)
            : [];
        var slots = offered
            .Select(start => new MeetingAvailabilitySlotDto(
                start.ToString("HH:mm", CultureInfo.InvariantCulture),
                open
                && MeetingSlotRules.ValidateWindow(intake, day, start, duration, now) is null
                && !MeetingSlotRules.Overlaps(busy, day, start, duration)))
            .ToArray();

        return new GetMeetingAvailabilitySuccess(
            new MeetingAvailabilityDto(
                day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                duration,
                slots,
                intake.Schedule.TimeZoneId));
    }

    private static GetMeetingAvailabilityFailure Bad(string detail) => new(400, "ASQ-VALIDATION", detail);
}
