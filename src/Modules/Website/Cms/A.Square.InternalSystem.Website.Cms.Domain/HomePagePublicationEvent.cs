namespace A.Square.InternalSystem.Website.Content.Domain;

public sealed class HomePagePublicationEvent
{
    public Guid Id { get; set; }

    public Guid HomePageContentId { get; set; }

    public Guid HomePageContentRevisionId { get; set; }

    public required string ActorKind { get; set; }

    public Guid? EntraTenantId { get; set; }

    public Guid? ActorObjectId { get; set; }

    public string? SystemActorCode { get; set; }

    public string? BaselineId { get; set; }

    public string? BaselinePayloadSha256 { get; set; }

    public Guid CorrelationId { get; set; }

    public DateTimeOffset PublishedAt { get; set; }
}
