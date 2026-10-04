namespace A.Square.InternalSystem.MeetingDetails.Domain;

public sealed class MeetingActionItem
{
    private MeetingActionItem()
    {
    }

    public MeetingActionItem(
        Guid id,
        Guid meetingDetailsId,
        string description,
        Guid? ownerEmployeeId,
        DateOnly? dueDate,
        Guid authorEmployeeId,
        int displayOrder,
        DateTimeOffset createdAt,
        DateTimeOffset? removedAt = null)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("An action item id is required.", nameof(id));
        }

        if (meetingDetailsId == Guid.Empty)
        {
            throw new ArgumentException("A meeting details id is required.", nameof(meetingDetailsId));
        }

        if (ownerEmployeeId == Guid.Empty)
        {
            throw new ArgumentException("An owner employee id must be nonempty when provided.", nameof(ownerEmployeeId));
        }

        if (authorEmployeeId == Guid.Empty)
        {
            throw new ArgumentException("An author employee id is required.", nameof(authorEmployeeId));
        }

        Id = id;
        MeetingDetailsId = meetingDetailsId;
        Description = description;
        OwnerEmployeeId = ownerEmployeeId;
        DueDate = dueDate;
        AuthorEmployeeId = authorEmployeeId;
        DisplayOrder = displayOrder;
        CreatedAt = createdAt;
        RemovedAt = removedAt;
    }

    public Guid Id { get; private set; }
    public Guid MeetingDetailsId { get; private set; }
    public string Description { get; private set; } = null!;
    public Guid? OwnerEmployeeId { get; private set; }
    public DateOnly? DueDate { get; private set; }
    public Guid AuthorEmployeeId { get; private set; }
    public int DisplayOrder { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? RemovedAt { get; set; }
}
