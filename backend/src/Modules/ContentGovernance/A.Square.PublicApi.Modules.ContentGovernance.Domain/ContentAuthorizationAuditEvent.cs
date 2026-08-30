namespace A.Square.PublicApi.Modules.ContentGovernance.Domain;

public sealed class ContentAuthorizationAuditEvent
{
    public Guid Id { get; set; }

    public DateTimeOffset OccurredAt { get; set; }

    public Guid ActorTenantId { get; set; }

    public Guid ActorObjectId { get; set; }

    public required string Action { get; set; }

    public required string SubjectKind { get; set; }

    public Guid SubjectId { get; set; }

    public Guid? RevisionId { get; set; }

    public required string Result { get; set; }

    public Guid? CorrelationId { get; set; }

    public string? DetailChecksum { get; set; }
}
