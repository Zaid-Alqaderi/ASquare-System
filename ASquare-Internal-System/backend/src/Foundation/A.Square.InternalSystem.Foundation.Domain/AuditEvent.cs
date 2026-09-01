namespace A.Square.InternalSystem.Foundation.Domain;

/// <summary>
/// Minimal append-only audit envelope required by Feature 10.
/// Snapshots contain metadata only and must never contain secrets or file bytes.
/// </summary>
public sealed class AuditEvent
{
    private AuditEvent()
    {
    }

    public AuditEvent(
        Guid id,
        Guid actorEmployeeId,
        string operation,
        string targetType,
        Guid targetId,
        string? beforeSnapshot,
        string? afterSnapshot,
        Guid correlationId,
        DateTimeOffset occurredAt)
    {
        Id = id;
        ActorEmployeeId = actorEmployeeId;
        Operation = operation;
        TargetType = targetType;
        TargetId = targetId;
        BeforeSnapshot = beforeSnapshot;
        AfterSnapshot = afterSnapshot;
        CorrelationId = correlationId;
        OccurredAt = occurredAt;
    }

    public Guid Id { get; private set; }

    public Guid ActorEmployeeId { get; private set; }

    public string Operation { get; private set; } = null!;

    public string TargetType { get; private set; } = null!;

    public Guid TargetId { get; private set; }

    public string? BeforeSnapshot { get; private set; }

    public string? AfterSnapshot { get; private set; }

    public Guid CorrelationId { get; private set; }

    public DateTimeOffset OccurredAt { get; private set; }
}
