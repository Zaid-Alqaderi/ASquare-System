namespace A.Square.PublicApi.Modules.Careers.Domain;

public sealed class CareerOpportunityAudit
{
    public Guid Id { get; set; }

    public Guid CareerOpportunityId { get; set; }

    public required string ActorSubject { get; set; }

    public required string ActorName { get; set; }

    public required string Action { get; set; }

    public required string SnapshotPayload { get; set; }

    public DateTimeOffset OccurredAt { get; set; }

    public string? CorrelationId { get; set; }
}
