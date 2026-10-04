namespace A.Square.InternalSystem.Calendar.Application;

public sealed record CalendarInternalParticipantCreateItem(
    Guid EmployeeId,
    string ParticipantRole);

public sealed record CalendarExternalParticipantCreateItem(
    string DisplayName,
    string? OrganizationName,
    string? Email);

public sealed class CalendarCreateDocument
{
    public required string EntryType { get; init; }
    public required string Title { get; init; }
    public string? Description { get; init; }
    public required bool IsAllDay { get; init; }
    public DateOnly? StartDate { get; init; }
    public DateOnly? EndDate { get; init; }
    public DateTimeOffset? StartsAt { get; init; }
    public DateTimeOffset? EndsAt { get; init; }
    public string? TimeZoneId { get; init; }
    public required string LocationType { get; init; }
    public string? LocationText { get; init; }

    /// <summary>Canonical AbsoluteUri when present.</summary>
    public string? OnlineMeetingUrl { get; init; }

    public Guid? DepartmentId { get; init; }
    public string? ProjectScope { get; init; }
    public string? ClientNameSnapshot { get; init; }

    /// <summary>Null means property omitted (defaults to empty before auto-Organizer).</summary>
    public IReadOnlyList<CalendarInternalParticipantCreateItem>? InternalParticipants { get; init; }

    /// <summary>Null means property omitted (defaults to empty). Forbidden types reject presence in the API parser.</summary>
    public IReadOnlyList<CalendarExternalParticipantCreateItem>? ExternalParticipants { get; init; }
}
