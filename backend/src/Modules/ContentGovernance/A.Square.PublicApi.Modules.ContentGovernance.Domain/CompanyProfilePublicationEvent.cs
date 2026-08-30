namespace A.Square.PublicApi.Modules.ContentGovernance.Domain;

public sealed class CompanyProfilePublicationEvent
{
    public Guid Id { get; set; }

    public Guid CompanyProfileId { get; set; }

    public Guid CompanyProfileRevisionId { get; set; }

    public required string ActorKind { get; set; }

    public Guid? EntraTenantId { get; set; }

    public Guid? ActorObjectId { get; set; }

    public string? SystemActorCode { get; set; }

    public string? BaselineId { get; set; }

    public string? BaselinePayloadSha256 { get; set; }

    public Guid CorrelationId { get; set; }

    public DateTimeOffset PublishedAt { get; set; }
}
