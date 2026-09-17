namespace A.Square.InternalSystem.Website.Submissions.Domain;

public sealed class MeetingBookingStatusHistory
{
    public Guid Id { get; set; }

    public Guid MeetingBookingId { get; set; }

    public string? PreviousBusinessStatus { get; set; }

    public required string NewBusinessStatus { get; set; }

    public DateTimeOffset ChangedAt { get; set; }

    public required string ReviewerSubject { get; set; }

    public string? ReviewerDisplaySnapshot { get; set; }

    public string? Reason { get; set; }

    public string? CorrelationId { get; set; }
}
