namespace A.Square.InternalSystem.Website.Submissions.Domain;

public sealed class MeetingType
{
    public Guid Id { get; set; }

    public required string Code { get; set; }

    public required string Name { get; set; }

    public bool IsActive { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
