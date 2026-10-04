using System.Text.Json;

namespace A.Square.InternalSystem.Application.Abstractions;

/// <summary>Who performed an audited operation. Only an employee has an <c>employees</c> row (D-028).</summary>
public enum SharedAuditActorKind
{
    /// <summary>A signed-in employee; <c>ActorEmployeeId</c> is required.</summary>
    Employee = 0,

    /// <summary>A Cloudflare worker authenticated by its rotated secret; <c>ActorSubjectId</c> is the worker id.</summary>
    Worker = 1,

    /// <summary>A machine client (for example the public-site BFF); <c>ActorSubjectId</c> is the machine client id.</summary>
    MachineClient = 2,
}

/// <param name="ActorEmployeeId">The acting employee, required when <paramref name="ActorKind"/> is <see cref="SharedAuditActorKind.Employee"/> and forbidden otherwise.</param>
/// <param name="ActorKind">Defaults to <see cref="SharedAuditActorKind.Employee"/>, so existing callers are unchanged.</param>
/// <param name="ActorSubjectId">The worker or machine-client id when the actor is not an employee.</param>
public sealed record SharedAuditEventAppendRequest(
    Guid CorrelationId,
    Guid? ActorEmployeeId,
    string ModuleCode,
    string ActionCode,
    string ResourceType,
    Guid? ResourceId,
    string Outcome,
    JsonDocument? BeforeSnapshot,
    JsonDocument? AfterSnapshot,
    int? SnapshotSchemaVersion,
    DateTimeOffset OccurredAt,
    SharedAuditActorKind ActorKind = SharedAuditActorKind.Employee,
    Guid? ActorSubjectId = null);

/// <summary>
/// Insert-only Shared Audit contract. Modules must not write shared_audit_events through ad-hoc DbSet usage.
/// </summary>
public interface ISharedAuditEventWriter
{
    Task AppendAsync(SharedAuditEventAppendRequest request, CancellationToken cancellationToken = default);
}
