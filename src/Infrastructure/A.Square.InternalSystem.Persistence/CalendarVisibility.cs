using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Calendar.Application;
using A.Square.InternalSystem.Calendar.Domain;
using A.Square.InternalSystem.Domain.Abstractions.Authorization;

namespace A.Square.InternalSystem.Persistence;

internal static class CalendarAuthorizationContextLoader
{
    public static Task<CurrentEmployeeAuthorizationContext?> LoadActiveAsync(
        InternalSystemDbContext database,
        Guid employeeId,
        CancellationToken cancellationToken) =>
        EmployeeAuthorizationContextLoader.LoadActiveAsync(database, employeeId, cancellationToken);
}

internal static class CalendarVisibility
{
    public static IQueryable<CalendarEntry> WhereVisibleTo(
        this IQueryable<CalendarEntry> entries,
        CurrentEmployeeAuthorizationContext caller,
        IQueryable<CalendarEntryParticipant> participants)
    {
        if (CalendarAuthorization.IsCeo(caller) ||
            CalendarAuthorization.HasActiveAdministrationRole(caller))
        {
            return entries;
        }

        var hasAdministrationRole = CalendarAuthorization.CanManageAnyProject(caller);
        var isCommittee = CalendarAuthorization.CanViewClientMeetings(caller);
        var activeDepartmentId = caller.ActiveDepartmentId;

        return entries.Where(entry =>
            entry.EntryType == CalendarEntryTypes.DepartmentMeeting ||
            entry.EntryType == CalendarEntryTypes.EventDate ||
            entry.EntryType == CalendarEntryTypes.OnSiteMeeting ||
            (entry.EntryType == CalendarEntryTypes.Project &&
             entry.ProjectScope == CalendarProjectScopes.CompanyWide) ||
            (entry.EntryType == CalendarEntryTypes.Project &&
             entry.ProjectScope == CalendarProjectScopes.Department &&
             (hasAdministrationRole ||
              (activeDepartmentId != null && entry.DepartmentId == activeDepartmentId))) ||
            (entry.EntryType == CalendarEntryTypes.ClientMeeting &&
             (isCommittee || participants.Any(participant =>
                 participant.CalendarEntryId == entry.Id &&
                 participant.EmployeeId == caller.EmployeeId &&
                 participant.RemovedAt == null))));
    }

    public static IQueryable<CalendarEntry> WhereProductFilter(
        this IQueryable<CalendarEntry> entries,
        string filter) =>
        filter switch
        {
            CalendarListFilters.All => entries,
            CalendarListFilters.DepartmentMeetings =>
                entries.Where(entry => entry.EntryType == CalendarEntryTypes.DepartmentMeeting),
            CalendarListFilters.Events =>
                entries.Where(entry => entry.EntryType == CalendarEntryTypes.EventDate),
            CalendarListFilters.Projects =>
                entries.Where(entry => entry.EntryType == CalendarEntryTypes.Project),
            CalendarListFilters.ClientMeetings =>
                entries.Where(entry => entry.EntryType == CalendarEntryTypes.ClientMeeting),
            CalendarListFilters.OnSiteMeetings =>
                entries.Where(entry => entry.EntryType == CalendarEntryTypes.OnSiteMeeting),
            _ => throw new ArgumentOutOfRangeException(nameof(filter), filter, "Unknown calendar list filter."),
        };
}
