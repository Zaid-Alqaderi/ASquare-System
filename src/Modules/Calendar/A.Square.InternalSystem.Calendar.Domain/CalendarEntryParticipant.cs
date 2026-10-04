namespace A.Square.InternalSystem.Calendar.Domain;

public sealed class CalendarEntryParticipant
{
    private CalendarEntryParticipant()
    {
    }

    public CalendarEntryParticipant(
        Guid id,
        Guid calendarEntryId,
        Guid employeeId,
        string participantRole,
        Guid addedByEmployeeId,
        DateTimeOffset addedAt,
        DateTimeOffset? removedAt = null)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("A participant id is required.", nameof(id));
        }

        if (calendarEntryId == Guid.Empty)
        {
            throw new ArgumentException("A calendar entry id is required.", nameof(calendarEntryId));
        }

        if (employeeId == Guid.Empty)
        {
            throw new ArgumentException("An employee id is required.", nameof(employeeId));
        }

        if (addedByEmployeeId == Guid.Empty)
        {
            throw new ArgumentException("An added-by employee id is required.", nameof(addedByEmployeeId));
        }

        Id = id;
        CalendarEntryId = calendarEntryId;
        EmployeeId = employeeId;
        ParticipantRole = participantRole;
        AddedByEmployeeId = addedByEmployeeId;
        AddedAt = addedAt;
        RemovedAt = removedAt;
    }

    public Guid Id { get; private set; }
    public Guid CalendarEntryId { get; private set; }
    public Guid EmployeeId { get; private set; }
    public string ParticipantRole { get; private set; } = null!;
    public Guid AddedByEmployeeId { get; private set; }
    public DateTimeOffset AddedAt { get; private set; }
    public DateTimeOffset? RemovedAt { get; set; }
}
