namespace A.Square.InternalSystem.Calendar.Application;

public sealed record CalendarDepartmentRefDto(Guid Id, string Name);

public sealed record CalendarEmployeeRefDto(Guid EmployeeId, string DisplayName);

public sealed record CalendarInternalParticipantDto(
    Guid ParticipantId,
    Guid EmployeeId,
    string DisplayName,
    string ParticipantRole);

public sealed record CalendarExternalParticipantDto(
    Guid ExternalParticipantId,
    string DisplayName,
    string? OrganizationName,
    string? Email);

public sealed record CalendarEntryListItemDto(
    Guid Id,
    string EntryType,
    string Title,
    string? ProjectScope,
    CalendarDepartmentRefDto? Department,
    string? ClientNameSnapshot,
    bool IsAllDay,
    DateOnly? StartDate,
    DateOnly? EndDate,
    DateTimeOffset? StartsAt,
    DateTimeOffset? EndsAt,
    string? TimeZoneId,
    string LocationType,
    string Status);

public sealed record CalendarEntryDetailDto(
    Guid Id,
    string EntryType,
    string Title,
    string? Description,
    string? ProjectScope,
    CalendarDepartmentRefDto? Department,
    string? ClientNameSnapshot,
    bool IsAllDay,
    DateOnly? StartDate,
    DateOnly? EndDate,
    DateTimeOffset? StartsAt,
    DateTimeOffset? EndsAt,
    string? TimeZoneId,
    string LocationType,
    string? LocationText,
    string? OnlineMeetingUrl,
    string Status,
    Guid RowVersion,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    CalendarEmployeeRefDto CreatedBy,
    CalendarEmployeeRefDto? CancelledBy,
    DateTimeOffset? CancelledAt,
    CalendarEmployeeRefDto? ArchivedBy,
    DateTimeOffset? ArchivedAt,
    IReadOnlyList<CalendarInternalParticipantDto> InternalParticipants,
    IReadOnlyList<CalendarExternalParticipantDto> ExternalParticipants);

public sealed record CalendarEntryListResult(
    IReadOnlyList<CalendarEntryListItemDto> Items,
    int Page,
    int PageSize,
    int TotalCount);

public sealed record CalendarListQuery(
    string Filter,
    string Status,
    string? TimePhase,
    DateOnly? From,
    DateOnly? To,
    Guid? DepartmentId,
    int Page,
    int PageSize,
    string? Search);

public static class CalendarListFilters
{
    public const string All = "All";
    public const string DepartmentMeetings = "DepartmentMeetings";
    public const string Events = "Events";
    public const string Projects = "Projects";
    public const string ClientMeetings = "ClientMeetings";
    public const string OnSiteMeetings = "OnSiteMeetings";

    public static readonly HashSet<string> AllValues = new(StringComparer.Ordinal)
    {
        All,
        DepartmentMeetings,
        Events,
        Projects,
        ClientMeetings,
        OnSiteMeetings,
    };
}

public static class CalendarStatusFilters
{
    public const string Scheduled = "Scheduled";
    public const string Cancelled = "Cancelled";
    public const string Archived = "Archived";
    public const string Any = "Any";

    public static readonly HashSet<string> AllValues = new(StringComparer.Ordinal)
    {
        Scheduled,
        Cancelled,
        Archived,
        Any,
    };
}

public static class CalendarTimePhases
{
    public const string Upcoming = "Upcoming";
    public const string Past = "Past";

    public static readonly HashSet<string> AllValues = new(StringComparer.Ordinal)
    {
        Upcoming,
        Past,
    };
}

public abstract record CalendarCreateResult
{
    public sealed record Success(CalendarEntryDetailDto Entry) : CalendarCreateResult;

    public sealed record ValidationFailed(string Detail) : CalendarCreateResult;

    public sealed record Denied : CalendarCreateResult;
}

public abstract record CalendarUpdateResult
{
    public sealed record Success(CalendarEntryDetailDto Entry) : CalendarUpdateResult;

    public sealed record NoOp(CalendarEntryDetailDto Entry) : CalendarUpdateResult;

    public sealed record ValidationFailed(string Detail) : CalendarUpdateResult;

    public sealed record NotFound : CalendarUpdateResult;

    public sealed record ConcurrencyConflict : CalendarUpdateResult;

    public sealed record Denied : CalendarUpdateResult;

    public sealed record Conflict(string Detail) : CalendarUpdateResult;
}

public abstract record CalendarLifecycleResult
{
    public sealed record Success(CalendarEntryDetailDto Entry) : CalendarLifecycleResult;

    public sealed record NoOp(CalendarEntryDetailDto Entry) : CalendarLifecycleResult;

    public sealed record ValidationFailed(string Detail) : CalendarLifecycleResult;

    public sealed record NotFound : CalendarLifecycleResult;

    public sealed record ConcurrencyConflict : CalendarLifecycleResult;

    public sealed record Denied : CalendarLifecycleResult;

    public sealed record Conflict(string Detail) : CalendarLifecycleResult;
}

public abstract record CalendarParticipantsPutResult
{
    public sealed record Success(CalendarEntryDetailDto Entry) : CalendarParticipantsPutResult;

    public sealed record NoOp(CalendarEntryDetailDto Entry) : CalendarParticipantsPutResult;

    public sealed record ValidationFailed(string Detail) : CalendarParticipantsPutResult;

    public sealed record NotFound : CalendarParticipantsPutResult;

    public sealed record ConcurrencyConflict : CalendarParticipantsPutResult;

    public sealed record Denied : CalendarParticipantsPutResult;

    public sealed record Conflict(string Detail) : CalendarParticipantsPutResult;
}

public interface ICalendarQueryService
{
    Task<CalendarEntryListResult> ListAsync(
        CalendarListQuery query,
        CancellationToken cancellationToken = default);

    Task<CalendarEntryDetailDto?> GetVisibleAsync(
        Guid entryId,
        CancellationToken cancellationToken = default);
}

public interface ICalendarCommandService
{
    Task<CalendarCreateResult> CreateAsync(
        Guid callerEmployeeId,
        CalendarCreateDocument document,
        CancellationToken cancellationToken = default);

    Task<CalendarUpdateResult> UpdateAsync(
        Guid callerEmployeeId,
        Guid entryId,
        CalendarPatchDocument document,
        CancellationToken cancellationToken = default);

    Task<CalendarLifecycleResult> CancelAsync(
        Guid callerEmployeeId,
        Guid entryId,
        Guid rowVersion,
        CancellationToken cancellationToken = default);

    Task<CalendarLifecycleResult> ArchiveAsync(
        Guid callerEmployeeId,
        Guid entryId,
        Guid rowVersion,
        CancellationToken cancellationToken = default);

    Task<CalendarLifecycleResult> RestoreAsync(
        Guid callerEmployeeId,
        Guid entryId,
        Guid rowVersion,
        CancellationToken cancellationToken = default);

    Task<CalendarParticipantsPutResult> ReplaceParticipantsAsync(
        Guid callerEmployeeId,
        Guid entryId,
        CalendarParticipantsPutDocument document,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Persists CalendarEntryCreateDenied for an authenticated active caller who failed create authorization
    /// after a syntactically valid create document. resource_id is null.
    /// </summary>
    Task RecordCreateDeniedAsync(
        Guid actorEmployeeId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Persists CalendarEntryManageDenied for a visible entry the caller cannot manage.
    /// </summary>
    Task RecordManageDeniedAsync(
        Guid actorEmployeeId,
        Guid opaqueEntryId,
        CancellationToken cancellationToken = default);
}
