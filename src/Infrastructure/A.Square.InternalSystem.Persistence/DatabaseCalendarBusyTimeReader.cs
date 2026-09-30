using A.Square.InternalSystem.Calendar.Application;
using A.Square.InternalSystem.Calendar.Domain;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Persistence;

public sealed class DatabaseCalendarBusyTimeReader(InternalSystemDbContext database) : ICalendarBusyTimeReader
{
    private static readonly string[] BlockingTypes =
    [
        CalendarEntryTypes.DepartmentMeeting,
        CalendarEntryTypes.ClientMeeting,
        CalendarEntryTypes.OnSiteMeeting,
    ];

    public async Task<IReadOnlyList<CalendarBusyRange>> GetBusyRangesAsync(
        DateTimeOffset from,
        DateTimeOffset to,
        CancellationToken cancellationToken = default)
    {
        if (to <= from)
        {
            return [];
        }

        var fromUtc = from.ToUniversalTime();
        var toUtc = to.ToUniversalTime();
        var rows = await database.CalendarEntries
            .AsNoTracking()
            .Where(entry => !entry.IsAllDay
                && entry.Status == CalendarEntryStatuses.Scheduled
                && BlockingTypes.Contains(entry.EntryType)
                && entry.StartsAt < toUtc
                && entry.EndsAt > fromUtc)
            .OrderBy(entry => entry.StartsAt)
            .Select(entry => new { entry.StartsAt, entry.EndsAt })
            .ToListAsync(cancellationToken);

        return rows
            .Select(row => new CalendarBusyRange(row.StartsAt!.Value, row.EndsAt!.Value))
            .ToArray();
    }
}
