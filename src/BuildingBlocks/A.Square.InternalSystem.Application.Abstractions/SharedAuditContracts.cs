using System.Text.Json;

namespace A.Square.InternalSystem.Application.Abstractions;

public sealed record SharedAuditEventAppendRequest(
    Guid CorrelationId,
    Guid ActorEmployeeId,
    string ModuleCode,
    string ActionCode,
    string ResourceType,
    Guid? ResourceId,
    string Outcome,
    JsonDocument? BeforeSnapshot,
    JsonDocument? AfterSnapshot,
    int? SnapshotSchemaVersion,
    DateTimeOffset OccurredAt);

/// <summary>
/// Insert-only Shared Audit contract. Modules must not write shared_audit_events through ad-hoc DbSet usage.
/// </summary>
public interface ISharedAuditEventWriter
{
    Task AppendAsync(SharedAuditEventAppendRequest request, CancellationToken cancellationToken = default);
}
