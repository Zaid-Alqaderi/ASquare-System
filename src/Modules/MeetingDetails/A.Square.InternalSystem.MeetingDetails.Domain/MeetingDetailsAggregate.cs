using A.Square.InternalSystem.Domain.Abstractions;

namespace A.Square.InternalSystem.MeetingDetails.Domain;

/// <summary>
/// The append-only meeting-details header for one calendar entry. Content itself (notes, discussion points,
/// decisions, action items) lives in child tables where each row is attributed to the participant who added it;
/// this header only tracks when the record was opened and last touched.
/// </summary>
public sealed class MeetingDetailsAggregate : IOptimisticallyConcurrent
{
    private MeetingDetailsAggregate()
    {
    }

    public MeetingDetailsAggregate(
        Guid id,
        Guid calendarEntryId,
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

        if (rowVersion == Guid.Empty)
        {
            throw new ArgumentException("A row version is required.", nameof(rowVersion));
        }

        Id = id;
        CalendarEntryId = calendarEntryId;
        CreatedAt = createdAt;
        UpdatedAt = updatedAt;
        RowVersion = rowVersion;
    }

    public Guid Id { get; private set; }
    public Guid CalendarEntryId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public Guid RowVersion { get; set; }
}
