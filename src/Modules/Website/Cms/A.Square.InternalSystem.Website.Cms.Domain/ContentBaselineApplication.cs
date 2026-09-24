namespace A.Square.InternalSystem.Website.Content.Domain;

public sealed class ContentBaselineApplication
{
    public Guid Id { get; set; }

    public required string BaselineId { get; set; }

    public required string ContentChecksum { get; set; }

    public DateTimeOffset AppliedAt { get; set; }

    public required string SystemActorCode { get; set; }

    public Guid MigrationCorrelationId { get; set; }
}
