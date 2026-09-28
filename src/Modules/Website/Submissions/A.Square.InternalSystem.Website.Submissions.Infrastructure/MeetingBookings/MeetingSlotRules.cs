using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Website.Content.Domain;
using A.Square.InternalSystem.Website.Submissions.Domain;
using A.Square.InternalSystem.Website.Submissions.Infrastructure.Settings;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace A.Square.InternalSystem.Website.Submissions.Infrastructure.MeetingBookings;

/// <summary>
/// The server-side rules for a meeting slot: it must be in the future, sit fully inside one window of the global
/// schedule on its grid, and not overlap another live booking.
/// </summary>
internal static class MeetingSlotRules
{
    public const string SlotTakenDetail = "That time is no longer available. Please pick another time.";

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

        return snapshot.Schedule.FitsMeeting(date, start, durationMinutes)
            ? null
            : "That time is outside our available hours.";
    }

    public static async Task<bool> IsTakenAsync(
        IInternalSystemDbSession dbContext,
        DateOnly date,
        TimeOnly start,
        int durationMinutes,
        CancellationToken cancellationToken)
    {
        var sameDay = await BookedOnAsync(dbContext, date, cancellationToken);
        return Overlaps(sameDay, start, durationMinutes);
    }

    /// <summary>The live (not cancelled) bookings of a date. Small per day, so overlap is decided in memory.</summary>
    public static async Task<IReadOnlyList<(TimeOnly Start, int Duration)>> BookedOnAsync(
        IInternalSystemDbSession dbContext,
        DateOnly date,
        CancellationToken cancellationToken)
    {
        var rows = await dbContext.Set<MeetingBooking>()
            .AsNoTracking()
            .Where(booking => booking.ScheduledDate == date
                && booking.BusinessStatus != MeetingBookingBusinessStatuses.Cancelled)
            .Select(booking => new { booking.StartTime, booking.DurationMinutes })
            .ToListAsync(cancellationToken);
        return rows.Select(row => (row.StartTime, row.DurationMinutes)).ToArray();
    }

    /// <summary>The live (not cancelled) bookings of every date in <c>[from, to]</c>, grouped by date.</summary>
    public static async Task<ILookup<DateOnly, (TimeOnly Start, int Duration)>> BookedBetweenAsync(
        IInternalSystemDbSession dbContext,
        DateOnly from,
        DateOnly to,
        CancellationToken cancellationToken)
    {
        var rows = await dbContext.Set<MeetingBooking>()
            .AsNoTracking()
            .Where(booking => booking.ScheduledDate >= from
                && booking.ScheduledDate <= to
                && booking.BusinessStatus != MeetingBookingBusinessStatuses.Cancelled)
            .Select(booking => new { booking.ScheduledDate, booking.StartTime, booking.DurationMinutes })
            .ToListAsync(cancellationToken);
        return rows.ToLookup(row => row.ScheduledDate, row => (row.StartTime, row.DurationMinutes));
    }

    public static bool Overlaps(IReadOnlyList<(TimeOnly Start, int Duration)> booked, TimeOnly start, int durationMinutes)
    {
        var end = start.AddMinutes(durationMinutes);
        return booked.Any(other => start < other.Start.AddMinutes(other.Duration) && other.Start < end);
    }

    /// <summary>23P01: the <c>ex_meeting_bookings_no_overlap</c> constraint lost a race with another booking.</summary>
    public static bool IsSlotConflict(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is PostgresException { SqlState: "23P01" })
            {
                return true;
            }
        }

        return false;
    }
}
