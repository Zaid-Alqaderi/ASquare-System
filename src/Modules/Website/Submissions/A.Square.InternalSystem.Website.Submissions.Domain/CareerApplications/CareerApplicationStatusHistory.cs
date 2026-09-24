namespace A.Square.InternalSystem.Website.Submissions.Domain;

public sealed class CareerApplicationStatusHistory
{
    public Guid Id { get; set; }

    public Guid CareerApplicationId { get; set; }

    public string? PreviousBusinessStatus { get; set; }

    public required string NewBusinessStatus { get; set; }

    public DateTimeOffset ChangedAt { get; set; }

    public required string ReviewerSubject { get; set; }

    public string? ReviewerDisplaySnapshot { get; set; }

    public string? Reason { get; set; }

    public string? CorrelationId { get; set; }
}
