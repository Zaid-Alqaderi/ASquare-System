using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Calendar.Application;
using A.Square.InternalSystem.Calendar.Domain;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Persistence;

public sealed class DatabaseCalendarMeetingDetailsParentAccess(
    InternalSystemDbContext database) : ICalendarMeetingDetailsParentAccess
{
    public Task<CalendarMeetingDetailsParentDto?> GetVisibleParentAsync(
        Guid calendarEntryId,
        CurrentEmployeeAuthorizationContext caller,
        CancellationToken cancellationToken = default) =>
        QueryVisibleParent(calendarEntryId, caller)
            .AsNoTracking()
            .SingleOrDefaultAsync(cancellationToken);

    public Task<CalendarMeetingDetailsParentDto?> LockVisibleParentForMutationAsync(
        Guid calendarEntryId,
        CurrentEmployeeAuthorizationContext caller,
        CancellationToken cancellationToken = default) =>
        QueryVisibleParent(calendarEntryId, caller)
            .TagWith(MeetingDetailsForUpdateCommandInterceptor.ParentForUpdateTag)
            .SingleOrDefaultAsync(cancellationToken);

    private IQueryable<CalendarMeetingDetailsParentDto> QueryVisibleParent(
        Guid calendarEntryId,
        CurrentEmployeeAuthorizationContext caller) =>
        database.CalendarEntries
            .Where(entry => entry.Id == calendarEntryId)
            .WhereVisibleTo(caller, database.CalendarEntryParticipants)
            .Select(entry => new CalendarMeetingDetailsParentDto(
                entry.Id,
                entry.EntryType,
                entry.Status,
                entry.DepartmentId,
                entry.CreatedByEmployeeId,
                entry.Title,
                entry.IsAllDay,
                entry.StartDate,
                entry.EndDate,
                entry.StartsAt,
                entry.EndsAt,
                entry.TimeZoneId,
                database.CalendarEntryParticipants.Any(participant =>
                    participant.CalendarEntryId == entry.Id &&
                    participant.EmployeeId == caller.EmployeeId &&
                    participant.RemovedAt == null)));
}
