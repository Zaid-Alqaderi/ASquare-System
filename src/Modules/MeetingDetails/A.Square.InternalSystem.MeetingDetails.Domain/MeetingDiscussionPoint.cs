namespace A.Square.InternalSystem.MeetingDetails.Domain;

public sealed class MeetingDiscussionPoint
{
    private MeetingDiscussionPoint()
    {
    }

    public MeetingDiscussionPoint(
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
            throw new ArgumentException("A discussion point id is required.", nameof(id));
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
