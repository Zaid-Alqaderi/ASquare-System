namespace A.Square.PublicApi.Modules.ContentGovernance.Domain;

public sealed class DepartmentPublicationEvent
{
    public Guid Id { get; set; }

    public Guid DepartmentId { get; set; }

    public Guid DepartmentRevisionId { get; set; }

    public required string ActorKind { get; set; }

    public Guid? EntraTenantId { get; set; }

    public Guid? ActorObjectId { get; set; }

    public string? SystemActorCode { get; set; }

    public string? BaselineId { get; set; }

    public string? BaselinePayloadSha256 { get; set; }

    public Guid CorrelationId { get; set; }

    public DateTimeOffset PublishedAt { get; set; }
}
