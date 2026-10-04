namespace A.Square.InternalSystem.MeetingDetails.Domain;

/// <summary>
/// One free-text note contributed by a participant. Replaces the old single Summary/AdditionalNotes scalars:
/// any number of participants can each add their own note and every one of them is kept, attributed and timestamped.
/// </summary>
public sealed class MeetingNote
{
    private MeetingNote()
    {
    }

    public MeetingNote(
        Guid id,
        Guid meetingDetailsId,
        string content,
        Guid authorEmployeeId,
        int displayOrder,
        DateTimeOffset createdAt,
        DateTimeOffset? removedAt = null)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("A note id is required.", nameof(id));
        }

        if (meetingDetailsId == Guid.Empty)
        {
            throw new ArgumentException("A meeting details id is required.", nameof(meetingDetailsId));
        }

        if (authorEmployeeId == Guid.Empty)
        {
            throw new ArgumentException("An author employee id is required.", nameof(authorEmployeeId));
        }

        Id = id;
        MeetingDetailsId = meetingDetailsId;
        Content = content;
        AuthorEmployeeId = authorEmployeeId;
        DisplayOrder = displayOrder;
        CreatedAt = createdAt;
        RemovedAt = removedAt;
    }

    public Guid Id { get; private set; }
    public Guid MeetingDetailsId { get; private set; }
    public string Content { get; private set; } = null!;
    public Guid AuthorEmployeeId { get; private set; }
    public int DisplayOrder { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? RemovedAt { get; set; }
}
