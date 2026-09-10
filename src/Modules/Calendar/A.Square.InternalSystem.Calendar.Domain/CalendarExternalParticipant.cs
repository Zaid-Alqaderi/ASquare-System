namespace A.Square.InternalSystem.Calendar.Domain;

public sealed class CalendarExternalParticipant
{
    private CalendarExternalParticipant()
    {
    }

    public CalendarExternalParticipant(
        Guid id,
        Guid calendarEntryId,
        string displayName,
        string? organizationName,
        string? email,
        DateTimeOffset createdAt,
        DateTimeOffset? removedAt = null)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("An external participant id is required.", nameof(id));
        }

        if (calendarEntryId == Guid.Empty)
        {
            throw new ArgumentException("A calendar entry id is required.", nameof(calendarEntryId));
        }

        Id = id;
        CalendarEntryId = calendarEntryId;
        DisplayName = displayName;
        OrganizationName = organizationName;
        Email = email;
        CreatedAt = createdAt;
        RemovedAt = removedAt;
    }

    public Guid Id { get; private set; }
    public Guid CalendarEntryId { get; private set; }
    public string DisplayName { get; private set; } = null!;
    public string? OrganizationName { get; private set; }
    public string? Email { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? RemovedAt { get; set; }
}
