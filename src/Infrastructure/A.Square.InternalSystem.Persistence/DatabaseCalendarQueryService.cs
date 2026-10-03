using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Calendar.Application;
using A.Square.InternalSystem.Calendar.Domain;
using A.Square.InternalSystem.Organization.Domain;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Persistence;

public sealed class DatabaseCalendarQueryService(
    InternalSystemDbContext database,
    TimeProvider timeProvider,
    IExternalRequestIdentityAccessor identityAccessor,
    ICurrentEmployeeContextResolver employeeResolver) : ICalendarQueryService
{
    public async Task<CalendarEntryListResult> ListAsync(
        CalendarListQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var caller = await ResolveActiveCallerAsync(cancellationToken)
            ?? throw new InvalidOperationException("An active authenticated caller is required for calendar list.");

        if (!CalendarListQueryConstraints.TryGetSkipOffset(query.Page, query.PageSize, out var skipOffset, out var pagingError))
        {
            throw new ArgumentOutOfRangeException(nameof(query), pagingError);
        }

        DateOnly? exclusiveToDate = null;
        if (query.To is DateOnly inclusiveTo)
        {
            if (!CalendarListQueryConstraints.TryGetExclusiveUpperBound(inclusiveTo, out var parsedExclusiveTo, out var toError))
            {
                throw new ArgumentOutOfRangeException(nameof(query), toError);
            }

            exclusiveToDate = parsedExclusiveTo;
        }

        var search = CalendarFieldNormalization.CanonicalTrimToNull(query.Search);
        if (search is not null &&
            CalendarFieldNormalization.UnicodeScalarCount(search) > CalendarFieldNormalization.SearchMaxScalars)
        {
            throw new ArgumentOutOfRangeException(nameof(query), "Search must not exceed 100 Unicode scalar values.");
        }

        if (query.From is DateOnly from && query.To is DateOnly to && from > to)
        {
            throw new ArgumentOutOfRangeException(nameof(query), "from must not be after to.");
        }

        var now = timeProvider.GetUtcNow();
        var today = DateOnly.FromDateTime(now.UtcDateTime);

        var entries = database.CalendarEntries.AsNoTracking()
            .WhereVisibleTo(caller, database.CalendarEntryParticipants)
            .WhereProductFilter(query.Filter);

        if (!string.Equals(query.Status, CalendarStatusFilters.Any, StringComparison.Ordinal))
        {
            entries = entries.Where(entry => entry.Status == query.Status);
        }

        if (string.Equals(query.TimePhase, CalendarTimePhases.Upcoming, StringComparison.Ordinal))
        {
            entries = entries.Where(entry =>
                (entry.IsAllDay && entry.EndDate >= today) ||
                (!entry.IsAllDay && entry.EndsAt > now));
        }
        else if (string.Equals(query.TimePhase, CalendarTimePhases.Past, StringComparison.Ordinal))
        {
            entries = entries.Where(entry =>
                (entry.IsAllDay && entry.EndDate < today) ||
                (!entry.IsAllDay && entry.EndsAt <= now));
        }

        if (query.From is DateOnly rangeFrom || query.To is DateOnly rangeTo)
        {
            DateTimeOffset? fromInclusive = query.From is DateOnly f
                ? new DateTimeOffset(f.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero)
                : null;
            DateTimeOffset? toExclusive = exclusiveToDate is DateOnly exclusiveDate
                ? new DateTimeOffset(exclusiveDate.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero)
                : null;

            entries = entries.Where(entry =>
                (entry.IsAllDay &&
                 (query.To == null || entry.StartDate <= query.To) &&
                 (query.From == null || entry.EndDate >= query.From)) ||
                (!entry.IsAllDay &&
                 (toExclusive == null || entry.StartsAt < toExclusive) &&
                 (fromInclusive == null || entry.EndsAt > fromInclusive)));
        }

        if (query.DepartmentId is Guid departmentId)
        {
            entries = entries.Where(entry => entry.DepartmentId == departmentId);
        }

        if (search is not null)
        {
            var pattern = "%" + CalendarFieldNormalization.EscapeIlikePattern(search) + "%";
            entries = entries.Where(entry =>
                EF.Functions.ILike(entry.Title, pattern, "\\") ||
                (entry.EntryType == CalendarEntryTypes.ClientMeeting &&
                 entry.ClientNameSnapshot != null &&
                 EF.Functions.ILike(entry.ClientNameSnapshot, pattern, "\\")));
        }

        var totalCount = await entries.CountAsync(cancellationToken);

        // D-009 §15.4: all-day → start_date::timestamp AT TIME ZONE 'UTC'; timed → starts_at.
        // Tie-break: id ASC.
        var pageRows = await ApplyUtcInstantOrdering(entries)
            .Skip(skipOffset)
            .Take(query.PageSize)
            .ToListAsync(cancellationToken);

        var departmentIds = pageRows
            .Where(entry => entry.DepartmentId is not null)
            .Select(entry => entry.DepartmentId!.Value)
            .Distinct()
            .ToArray();

        var departments = await database.Departments.AsNoTracking()
            .Where(department => departmentIds.Contains(department.Id))
            .ToDictionaryAsync(department => department.Id, cancellationToken);

        var items = pageRows
            .Select(entry => CalendarEntryMapping.ToListItem(
                entry,
                entry.DepartmentId is Guid id && departments.TryGetValue(id, out var department)
                    ? department
                    : null))
            .ToList();

        return new CalendarEntryListResult(items, query.Page, query.PageSize, totalCount);
    }

    public async Task<CalendarEntryDetailDto?> GetVisibleAsync(
        Guid entryId,
        CancellationToken cancellationToken = default)
    {
        var caller = await ResolveActiveCallerAsync(cancellationToken)
            ?? throw new InvalidOperationException("An active authenticated caller is required for calendar detail.");

        var visible = await database.CalendarEntries.AsNoTracking()
            .WhereVisibleTo(caller, database.CalendarEntryParticipants)
            .Where(entry => entry.Id == entryId)
            .Select(entry => entry.Id)
            .SingleOrDefaultAsync(cancellationToken);

        if (visible == Guid.Empty)
        {
            return null;
        }

        return await CalendarEntryMapping.LoadDetailAsync(database, entryId, cancellationToken);
    }

    private async Task<CurrentEmployeeAuthorizationContext?> ResolveActiveCallerAsync(
        CancellationToken cancellationToken)
    {
        var identity = await identityAccessor.ReadAsync(cancellationToken);
        var context = await employeeResolver.ResolveAsync(identity, cancellationToken);
        if (context is null ||
            !string.Equals(context.EmploymentStatus, "Active", StringComparison.Ordinal))
        {
            return null;
        }

        return context;
    }

    internal static IOrderedQueryable<CalendarEntry> ApplyUtcInstantOrdering(IQueryable<CalendarEntry> entries) =>
        entries
            .OrderBy(entry => entry.IsAllDay
                ? DateTime.SpecifyKind(entry.StartDate!.Value.ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc)
                : entry.StartsAt!.Value)
            .ThenBy(entry => entry.Id);
}
