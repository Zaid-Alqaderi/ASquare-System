using A.Square.InternalSystem.Calendar.Application;
using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Website.Content.Domain;
using A.Square.InternalSystem.Website.Submissions.Domain;
using A.Square.InternalSystem.Website.Submissions.Infrastructure.Settings;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace A.Square.InternalSystem.Website.Submissions.Infrastructure.MeetingBookings;

/// <summary>
/// The server-side rules for a meeting slot: it must be in the future and within the booking horizon, sit fully inside one
/// window of the global schedule on its grid, and not overlap another live booking or an internal Calendar meeting (D-043).
/// </summary>
internal static class MeetingSlotRules
{
    public const string SlotTakenDetail = "That time is no longer available. Please pick another time.";

    /// <summary>Widest UTC offset either way, so a UTC query window always covers the local days asked for.</summary>
    private static readonly TimeSpan MaxZoneOffset = TimeSpan.FromHours(14);

    /// <summary>Null when the slot is acceptable by time and schedule alone (overlap is checked separately).</summary>
    public static string? ValidateWindow(
        IntakeSnapshot snapshot,
        DateOnly date,
        TimeOnly start,
        int durationMinutes,
        DateTimeOffset now)
    {
        if (!snapshot.Schedule.IsReadable)
        {
            return "Meeting times are not configured.";
        }

        var localStart = date.ToDateTime(start);
        if (localStart <= snapshot.Schedule.ToLocal(now))
        {
            return "The meeting time must be in the future.";
        }

        if (!snapshot.Schedule.IsWithinBookingHorizon(date, now))
        {
            return "That date is too far ahead. Please pick an earlier date.";
        }

        return snapshot.Schedule.FitsMeeting(date, start, durationMinutes)
            ? null
            : "That time is outside our available hours.";
    }

    public static async Task<bool> IsTakenAsync(
        IInternalSystemDbSession dbContext,
        ICalendarBusyTimeReader calendar,
        AvailabilitySchedule schedule,
        DateOnly date,
        TimeOnly start,
        int durationMinutes,
        CancellationToken cancellationToken)
    {
        var busy = await BusyBetweenAsync(dbContext, calendar, schedule, date, date, cancellationToken);
        return Overlaps(busy, date, start, durationMinutes);
    }

    /// <summary>
    /// Every busy range touching the local dates <c>[from, to]</c>, in the schedule's local time: live (not cancelled)
    /// bookings plus internal Calendar meetings. Small per day, so overlap is decided in memory.
    /// </summary>
    public static async Task<IReadOnlyList<(DateTime Start, DateTime End)>> BusyBetweenAsync(
        IInternalSystemDbSession dbContext,
        ICalendarBusyTimeReader calendar,
        AvailabilitySchedule schedule,
        DateOnly from,
        DateOnly to,
        CancellationToken cancellationToken)
    {
        var bookings = await dbContext.Set<MeetingBooking>()
            .AsNoTracking()
            .Where(booking => booking.ScheduledDate >= from
                && booking.ScheduledDate <= to
                && booking.BusinessStatus != MeetingBookingBusinessStatuses.Cancelled)
            .Select(booking => new { booking.ScheduledDate, booking.StartTime, booking.DurationMinutes })
            .ToListAsync(cancellationToken);

        var busy = bookings
            .Select(row =>
            {
                var start = row.ScheduledDate.ToDateTime(row.StartTime);
                return (Start: start, End: start.AddMinutes(row.DurationMinutes));
            })
            .ToList();

        var windowStart = new DateTimeOffset(from.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero) - MaxZoneOffset;
        var windowEnd = new DateTimeOffset(to.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero) + MaxZoneOffset;
        var meetings = await calendar.GetBusyRangesAsync(windowStart, windowEnd, cancellationToken);
        busy.AddRange(meetings.Select(range => (schedule.ToLocal(range.StartsAt), schedule.ToLocal(range.EndsAt))));

        return busy;
    }

    public static bool Overlaps(
        IReadOnlyList<(DateTime Start, DateTime End)> busy,
        DateOnly date,
        TimeOnly start,
        int durationMinutes)
    {
        var slotStart = date.ToDateTime(start);
        var slotEnd = slotStart.AddMinutes(durationMinutes);
        return busy.Any(other => slotStart < other.End && other.Start < slotEnd);
    }

    /// <summary>
    /// The save lost a race with another booking on <c>ex_meeting_bookings_no_overlap</c>: 23P01, or 40P01 because
    /// concurrent inserts that each wait on the other's exclusion check are resolved by aborting one as a deadlock.
    /// </summary>
    public static bool IsSlotConflict(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is PostgresException { SqlState: "23P01" or "40P01" })
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// A failed <c>SaveChangesAsync</c>. Without a retrying execution strategy, EF wraps transient failures such as
    /// deadlocks in an <see cref="InvalidOperationException"/> around the <see cref="DbUpdateException"/>.
    /// </summary>
    public static bool IsSaveFailure(Exception exception) =>
        exception is DbUpdateException or InvalidOperationException { InnerException: DbUpdateException };
}
