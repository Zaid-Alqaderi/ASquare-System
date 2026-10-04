using A.Square.InternalSystem.Application.Abstractions;

namespace A.Square.InternalSystem.Calendar.Application;

public sealed record CalendarMeetingDetailsParentDto(
    Guid CalendarEntryId,
    string EntryType,
    string Status,
    Guid? DepartmentId,
    Guid CreatedByEmployeeId,
    string Title,
    bool IsAllDay,
    DateOnly? StartDate,
    DateOnly? EndDate,
    DateTimeOffset? StartsAt,
    DateTimeOffset? EndsAt,
    string? TimeZoneId,
    /// <summary>Whether the caller is an active internal participant of the parent entry (Organizer or Attendee).</summary>
    bool CallerIsParticipant);

public interface ICalendarMeetingDetailsParentAccess
{
    Task<CalendarMeetingDetailsParentDto?> GetVisibleParentAsync(
        Guid calendarEntryId,
        CurrentEmployeeAuthorizationContext caller,
        CancellationToken cancellationToken = default);

    Task<CalendarMeetingDetailsParentDto?> LockVisibleParentForMutationAsync(
        Guid calendarEntryId,
        CurrentEmployeeAuthorizationContext caller,
        CancellationToken cancellationToken = default);
}
