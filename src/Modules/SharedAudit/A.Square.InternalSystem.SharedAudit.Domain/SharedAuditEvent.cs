namespace A.Square.InternalSystem.SharedAudit.Domain;

public static class SharedAuditOutcomes
{
    public const string Succeeded = "Succeeded";
    public const string Denied = "Denied";
}

public sealed class SharedAuditEvent
{
    private SharedAuditEvent()
    {
    }

    public SharedAuditEvent(
        Guid id,
        DateTimeOffset occurredAt,
        Guid correlationId,
        Guid actorEmployeeId,
        string moduleCode,
        string actionCode,
        string resourceType,
        Guid? resourceId,
        string outcome,
        string? beforeSnapshot,
        string? afterSnapshot,
        int? snapshotSchemaVersion)
    {
        if (actorEmployeeId == Guid.Empty)
        {
            throw new ArgumentException("An audit actor is required.", nameof(actorEmployeeId));
        }

        if (correlationId == Guid.Empty)
        {
            throw new ArgumentException("A correlation identifier is required.", nameof(correlationId));
        }

        Id = id == Guid.Empty ? throw new ArgumentException("An audit event id is required.", nameof(id)) : id;
        OccurredAt = occurredAt;
        CorrelationId = correlationId;
        ActorEmployeeId = actorEmployeeId;
        ModuleCode = RequireNonBlank(moduleCode, nameof(moduleCode));
        ActionCode = RequireNonBlank(actionCode, nameof(actionCode));
        ResourceType = RequireNonBlank(resourceType, nameof(resourceType));
        ResourceId = resourceId;
        Outcome = RequireOutcome(outcome);
        BeforeSnapshot = beforeSnapshot;
        AfterSnapshot = afterSnapshot;
        SnapshotSchemaVersion = snapshotSchemaVersion;
    }

    public Guid Id { get; private set; }
    public DateTimeOffset OccurredAt { get; private set; }
    public Guid CorrelationId { get; private set; }
    public Guid ActorEmployeeId { get; private set; }
    public string ModuleCode { get; private set; } = string.Empty;
    public string ActionCode { get; private set; } = string.Empty;
    public string ResourceType { get; private set; } = string.Empty;
    public Guid? ResourceId { get; private set; }
    public string Outcome { get; private set; } = string.Empty;
    public string? BeforeSnapshot { get; private set; }
    public string? AfterSnapshot { get; private set; }
    public int? SnapshotSchemaVersion { get; private set; }

    private static string RequireNonBlank(string value, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("A non-blank value is required.", parameterName);
        }

        return value;
    }

    private static string RequireOutcome(string outcome) =>
        outcome is SharedAuditOutcomes.Succeeded or SharedAuditOutcomes.Denied
            ? outcome
            : throw new ArgumentException("Outcome must be Succeeded or Denied.", nameof(outcome));
}
