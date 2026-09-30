using System.Globalization;
using A.Square.InternalSystem.Calendar.Application;
using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Website.Submissions.Application.MeetingBookings.GetMeetingAvailableDates;
using A.Square.InternalSystem.Website.Submissions.Domain;
using A.Square.InternalSystem.Website.Submissions.Infrastructure.Settings;

namespace A.Square.InternalSystem.Website.Submissions.Infrastructure.MeetingBookings;

internal sealed class GetMeetingAvailableDatesHandler(
    IInternalSystemDbSession dbContext,
    IWebsiteIntakeGate intakeGate,
    ICalendarBusyTimeReader calendar,
    TimeProvider timeProvider) : IGetMeetingAvailableDates
{
    public async Task<GetMeetingAvailableDatesResult> ExecuteAsync(
        string? from,
        string? to,
        string? durationMinutes,
        CancellationToken cancellationToken)
    {
        if (!TryDate(from, out var first))
        {
            return Bad("from must be a valid YYYY-MM-dd date.");
        }

        if (!TryDate(to, out var last))
        {
            return Bad("to must be a valid YYYY-MM-dd date.");
        }

        if (last < first)
        {
            return Bad("to must not be before from.");
        }

        if (last.DayNumber - first.DayNumber + 1 > IGetMeetingAvailableDates.MaxRangeDays)
        {
            return Bad($"The range may cover at most {IGetMeetingAvailableDates.MaxRangeDays} days.");
        }

        if (durationMinutes is null
            || !int.TryParse(durationMinutes, NumberStyles.None, CultureInfo.InvariantCulture, out var duration)
            || !MeetingBookingDurations.All.Contains(duration))
        {
            return Bad("durationMinutes must be one of: 30, 60.");
        }

        var intake = await intakeGate.LoadAsync(cancellationToken);
        var now = timeProvider.GetUtcNow();
        var dates = new List<string>();

        if (intake.Evaluate(IntakeChannel.MeetingBookings, now) == IntakeClosedReason.Open)
        {
            var busy = await MeetingSlotRules.BusyBetweenAsync(
                dbContext, calendar, intake.Schedule, first, last, cancellationToken);
            for (var day = first; day <= last; day = day.AddDays(1))
            {
                if (!intake.Schedule.IsWithinBookingHorizon(day, now))
                {
                    continue;
                }

                var hasFreeSlot = intake.Schedule.SlotStarts(day, duration).Any(start =>
                    MeetingSlotRules.ValidateWindow(intake, day, start, duration, now) is null
                    && !MeetingSlotRules.Overlaps(busy, day, start, duration));
                if (hasFreeSlot)
                {
                    dates.Add(Format(day));
                }
            }
        }

        return new GetMeetingAvailableDatesSuccess(
            new MeetingAvailableDatesDto(Format(first), Format(last), duration, dates));
    }

    private static bool TryDate(string? value, out DateOnly date) =>
        DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);

    private static string Format(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static GetMeetingAvailableDatesFailure Bad(string detail) => new(400, "ASQ-VALIDATION", detail);
}
