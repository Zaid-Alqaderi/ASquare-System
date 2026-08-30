namespace A.Square.PublicApi.Modules.ContentGovernance.Domain;

public sealed class EntraRoleAssignmentAuditEvent
{
    public Guid Id { get; set; }

    public Guid TenantId { get; set; }

    public required string EntraEventId { get; set; }

    public DateTimeOffset EventTimestamp { get; set; }

    public Guid? ActorObjectId { get; set; }

    public string? ActorObjectType { get; set; }

    public Guid? TargetObjectId { get; set; }

    public string? TargetObjectType { get; set; }

    public Guid? GroupOrRoleId { get; set; }

    public required string Operation { get; set; }

    public string? OldMembershipJson { get; set; }

    public string? NewMembershipJson { get; set; }

    public string? ResultStatus { get; set; }

    public string? CorrelationId { get; set; }

    public required string RawEventChecksum { get; set; }

    public DateTimeOffset IngestedAt { get; set; }
}
