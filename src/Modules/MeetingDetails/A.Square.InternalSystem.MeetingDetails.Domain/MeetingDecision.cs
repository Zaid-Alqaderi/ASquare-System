namespace A.Square.InternalSystem.MeetingDetails.Domain;

public sealed class MeetingDecision
{
    private MeetingDecision()
    {
    }

    public MeetingDecision(
        Guid id,
        Guid meetingDetailsId,
        string content,
        int displayOrder,
        DateTimeOffset createdAt,
        DateTimeOffset? removedAt = null)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("A decision id is required.", nameof(id));
        }

        if (meetingDetailsId == Guid.Empty)
        {
            throw new ArgumentException("A meeting details id is required.", nameof(meetingDetailsId));
        }

        Id = id;
        MeetingDetailsId = meetingDetailsId;
        Content = content;
        DisplayOrder = displayOrder;
        CreatedAt = createdAt;
        RemovedAt = removedAt;
    }

    public Guid Id { get; private set; }
    public Guid MeetingDetailsId { get; private set; }
    public string Content { get; private set; } = null!;
    public int DisplayOrder { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? RemovedAt { get; set; }
}
