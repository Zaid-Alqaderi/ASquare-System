using System.Collections.Immutable;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Calendar.Application;
using A.Square.InternalSystem.Calendar.Domain;
using A.Square.InternalSystem.Organization.Domain;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Persistence;

internal static class CalendarAuthorizationContextLoader
{
    public static async Task<CurrentEmployeeAuthorizationContext?> LoadActiveAsync(
        InternalSystemDbContext database,
        Guid employeeId,
        CancellationToken cancellationToken)
    {
        var status = await database.Employees
            .AsNoTracking()
            .Where(employee => employee.Id == employeeId && employee.EmploymentStatus == EmploymentStatus.Active)
            .Select(employee => (EmploymentStatus?)employee.EmploymentStatus)
            .SingleOrDefaultAsync(cancellationToken);

        if (status is null)
        {
            return null;
        }

        var activeDepartmentId = await database.EmployeeDepartmentMemberships
            .AsNoTracking()
            .Where(membership => membership.EmployeeId == employeeId && membership.EndedAt == null)
            .Select(membership => (Guid?)membership.DepartmentId)
            .SingleOrDefaultAsync(cancellationToken);

        var roleRows = await database.EmployeeRoleAssignments
            .AsNoTracking()
            .Where(assignment => assignment.EmployeeId == employeeId && assignment.EndedAt == null)
            .Join(
                database.Roles.AsNoTracking(),
                assignment => assignment.RoleId,
                role => role.Id,
                (assignment, role) => new
                {
                    RoleCode = role.Code,
                    assignment.ScopeDepartmentId,
                })
            .OrderBy(role => role.RoleCode)
            .ThenBy(role => role.ScopeDepartmentId)
            .ToListAsync(cancellationToken);

        var roles = roleRows
            .Select(role => new ActiveRoleGrant(role.RoleCode, role.ScopeDepartmentId))
            .ToImmutableArray();

        var groupRows = await database.OrganizationalGroupMemberships
            .AsNoTracking()
            .Where(membership => membership.EmployeeId == employeeId && membership.EndedAt == null)
            .Join(
                database.OrganizationalGroups.AsNoTracking().Where(group => group.IsActive),
                membership => membership.OrganizationalGroupId,
                group => group.Id,
                (_, group) => new
                {
                    GroupId = group.Id,
                    GroupCode = group.Code,
                })
            .OrderBy(group => group.GroupCode)
            .ThenBy(group => group.GroupId)
            .ToListAsync(cancellationToken);

        var groups = groupRows
            .Select(group => new ActiveOrganizationalGroup(group.GroupId, group.GroupCode))
            .ToImmutableArray();

        return new CurrentEmployeeAuthorizationContext(
            employeeId,
            status.Value.ToString(),
            activeDepartmentId,
            roles,
            groups);
    }
}

internal static class CalendarVisibility
{
    public static IQueryable<CalendarEntry> WhereVisibleTo(
        this IQueryable<CalendarEntry> entries,
        CurrentEmployeeAuthorizationContext caller)
    {
        if (CalendarAuthorization.IsCeo(caller))
        {
            return entries;
        }

        var hasAdministrationRole = CalendarAuthorization.HasActiveAdministrationRole(caller);
        var isCommittee = CalendarAuthorization.IsActiveAdministrationCommitteeMember(caller);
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
            (entry.EntryType == CalendarEntryTypes.ClientMeeting && isCommittee));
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
