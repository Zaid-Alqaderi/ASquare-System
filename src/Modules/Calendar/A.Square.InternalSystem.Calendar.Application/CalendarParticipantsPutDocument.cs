namespace A.Square.InternalSystem.Calendar.Application;

public sealed record CalendarInternalParticipantPutItem(
    Guid EmployeeId,
    string ParticipantRole);

public sealed record CalendarExternalParticipantPutItem(
    Guid? ExternalParticipantId,
    string DisplayName,
    string? OrganizationName,
    string? Email);

public sealed class CalendarParticipantsPutDocument
{
    public required Guid RowVersion { get; init; }
    public required IReadOnlyList<CalendarInternalParticipantPutItem> InternalParticipants { get; init; }
    public required IReadOnlyList<CalendarExternalParticipantPutItem> ExternalParticipants { get; init; }
}
