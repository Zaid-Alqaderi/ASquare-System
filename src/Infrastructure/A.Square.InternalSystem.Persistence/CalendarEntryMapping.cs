using A.Square.InternalSystem.Calendar.Application;
using A.Square.InternalSystem.Calendar.Domain;
using A.Square.InternalSystem.Organization.Domain;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Persistence;

internal static class CalendarEntryMapping
{
    public static CalendarEntryListItemDto ToListItem(
        CalendarEntry entry,
        Department? department) =>
        new(
            entry.Id,
            entry.EntryType,
            entry.Title,
            entry.ProjectScope,
            department is null ? null : new CalendarDepartmentRefDto(department.Id, department.DisplayName),
            entry.ClientNameSnapshot,
            entry.IsAllDay,
            entry.StartDate,
            entry.EndDate,
            entry.StartsAt,
            entry.EndsAt,
            entry.TimeZoneId,
            entry.LocationType,
            entry.Status);

    public static async Task<CalendarEntryDetailDto?> LoadDetailAsync(
        InternalSystemDbContext database,
        Guid entryId,
        CancellationToken cancellationToken)
    {
        var entry = await database.CalendarEntries.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == entryId, cancellationToken);
        if (entry is null)
        {
            return null;
        }

        return await ToDetailAsync(database, entry, cancellationToken);
    }

    public static async Task<CalendarEntryDetailDto> ToDetailAsync(
        InternalSystemDbContext database,
        CalendarEntry entry,
        CancellationToken cancellationToken)
    {
        CalendarDepartmentRefDto? department = null;
        if (entry.DepartmentId is Guid departmentId)
        {
            var departmentRow = await database.Departments.AsNoTracking()
                .Where(item => item.Id == departmentId)
                .Select(item => new { item.Id, item.DisplayName })
                .SingleOrDefaultAsync(cancellationToken);
            if (departmentRow is not null)
            {
                department = new CalendarDepartmentRefDto(departmentRow.Id, departmentRow.DisplayName);
            }
        }

        var employeeIds = new HashSet<Guid> { entry.CreatedByEmployeeId };
        if (entry.CancelledByEmployeeId is Guid cancelledBy)
        {
            employeeIds.Add(cancelledBy);
        }

        if (entry.ArchivedByEmployeeId is Guid archivedBy)
        {
            employeeIds.Add(archivedBy);
        }

        var internalRows = await database.CalendarEntryParticipants.AsNoTracking()
            .Where(participant => participant.CalendarEntryId == entry.Id && participant.RemovedAt == null)
            .ToListAsync(cancellationToken);

        foreach (var participant in internalRows)
        {
            employeeIds.Add(participant.EmployeeId);
        }

        var employees = await database.Employees.AsNoTracking()
            .Where(employee => employeeIds.Contains(employee.Id))
            .Select(employee => new { employee.Id, employee.DisplayName })
            .ToDictionaryAsync(employee => employee.Id, cancellationToken);

        string DisplayName(Guid id) =>
            employees.TryGetValue(id, out var row) ? row.DisplayName : string.Empty;

        var internalParticipants = internalRows
            .OrderBy(participant =>
                string.Equals(participant.ParticipantRole, CalendarParticipantRoles.Organizer, StringComparison.Ordinal)
                    ? 0
                    : 1)
            .ThenBy(participant => participant.EmployeeId)
            .ThenBy(participant => participant.Id)
            .Select(participant => new CalendarInternalParticipantDto(
                participant.Id,
                participant.EmployeeId,
                DisplayName(participant.EmployeeId),
                participant.ParticipantRole))
            .ToList();

        var externalParticipants = await database.CalendarExternalParticipants.AsNoTracking()
            .Where(participant => participant.CalendarEntryId == entry.Id && participant.RemovedAt == null)
            .OrderBy(participant => participant.DisplayName)
            .ThenBy(participant => participant.Id)
            .Select(participant => new CalendarExternalParticipantDto(
                participant.Id,
                participant.DisplayName,
                participant.OrganizationName,
                participant.Email))
            .ToListAsync(cancellationToken);

        return new CalendarEntryDetailDto(
            entry.Id,
            entry.EntryType,
            entry.Title,
            entry.Description,
            entry.ProjectScope,
            department,
            entry.ClientNameSnapshot,
            entry.IsAllDay,
            entry.StartDate,
            entry.EndDate,
            entry.StartsAt,
            entry.EndsAt,
            entry.TimeZoneId,
            entry.LocationType,
            entry.LocationText,
            entry.OnlineMeetingUrl,
            entry.Status,
            entry.RowVersion,
            entry.CreatedAt,
            entry.UpdatedAt,
            new CalendarEmployeeRefDto(entry.CreatedByEmployeeId, DisplayName(entry.CreatedByEmployeeId)),
            entry.CancelledByEmployeeId is Guid cancelledId
                ? new CalendarEmployeeRefDto(cancelledId, DisplayName(cancelledId))
                : null,
            entry.CancelledAt,
            entry.ArchivedByEmployeeId is Guid archivedId
                ? new CalendarEmployeeRefDto(archivedId, DisplayName(archivedId))
                : null,
            entry.ArchivedAt,
            internalParticipants,
            externalParticipants);
    }

    public static async Task<IReadOnlyList<CalendarAuditParticipantItem>> LoadActiveAuditParticipantsAsync(
        InternalSystemDbContext database,
        Guid entryId,
        CancellationToken cancellationToken)
    {
        var internals = await database.CalendarEntryParticipants.AsNoTracking()
            .Where(participant => participant.CalendarEntryId == entryId && participant.RemovedAt == null)
            .Select(participant => new
            {
                participant.Id,
                participant.ParticipantRole,
                participant.EmployeeId,
            })
            .ToListAsync(cancellationToken);

        var externals = await database.CalendarExternalParticipants.AsNoTracking()
            .Where(participant => participant.CalendarEntryId == entryId && participant.RemovedAt == null)
            .Select(participant => new
            {
                participant.Id,
                participant.DisplayName,
            })
            .ToListAsync(cancellationToken);

        var items = internals
            .Select(participant => CalendarAuditSnapshots.InternalItem(
                participant.Id,
                participant.ParticipantRole,
                participant.EmployeeId))
            .Concat(externals.Select(participant =>
                CalendarAuditSnapshots.ExternalItem(participant.Id, participant.DisplayName)))
            .ToArray();

        return CalendarAuditSnapshots.OrderParticipantItems(items);
    }
}
