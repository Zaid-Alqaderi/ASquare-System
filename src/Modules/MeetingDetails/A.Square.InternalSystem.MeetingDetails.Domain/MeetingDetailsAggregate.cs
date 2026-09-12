using A.Square.InternalSystem.Domain.Abstractions;

namespace A.Square.InternalSystem.MeetingDetails.Domain;

public sealed class MeetingDetailsAggregate : IOptimisticallyConcurrent
{
    private MeetingDetailsAggregate()
    {
    }

    public MeetingDetailsAggregate(
        Guid id,
        Guid calendarEntryId,
        string? summary,
        string? additionalNotes,
        Guid recordedByEmployeeId,
        DateTimeOffset createdAt,
        DateTimeOffset updatedAt,
        Guid rowVersion)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("A meeting details id is required.", nameof(id));
        }

        if (calendarEntryId == Guid.Empty)
        {
            throw new ArgumentException("A calendar entry id is required.", nameof(calendarEntryId));
        }

        if (recordedByEmployeeId == Guid.Empty)
        {
            throw new ArgumentException("A recorded-by employee id is required.", nameof(recordedByEmployeeId));
        }

        if (rowVersion == Guid.Empty)
        {
            throw new ArgumentException("A row version is required.", nameof(rowVersion));
        }

        Id = id;
        CalendarEntryId = calendarEntryId;
        Summary = summary;
        AdditionalNotes = additionalNotes;
        RecordedByEmployeeId = recordedByEmployeeId;
        CreatedAt = createdAt;
        UpdatedAt = updatedAt;
        RowVersion = rowVersion;
    }

    public Guid Id { get; private set; }
    public Guid CalendarEntryId { get; private set; }
    public string? Summary { get; set; }
    public string? AdditionalNotes { get; set; }
    public Guid RecordedByEmployeeId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public Guid RowVersion { get; set; }
}
