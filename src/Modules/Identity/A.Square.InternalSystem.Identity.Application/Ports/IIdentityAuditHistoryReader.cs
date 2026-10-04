namespace A.Square.InternalSystem.Identity.Application.Ports;

/// <summary>One row of an Identity resource's Shared Audit history. Never carries secret material.</summary>
public sealed record IdentityAuditHistoryEntry(
    Guid Id,
    DateTimeOffset OccurredAt,
    string ActionCode,
    string ActorKind,
    Guid? ActorEmployeeId,
    Guid? ActorSubjectId,
    bool Denied);

/// <summary>
/// Read-only access to <c>shared_audit_events</c> for one Identity resource (e.g. a machine-client credential),
/// newest first. Writes stay insert-only through <see cref="IIdentityAuditWriter"/> (D-028, D-034); this is display
/// only, for the Secret Management "Audit History" screen.
/// </summary>
public interface IIdentityAuditHistoryReader
{
    Task<IReadOnlyList<IdentityAuditHistoryEntry>> ListForResourceAsync(
        string resourceType,
        IReadOnlyCollection<Guid> resourceIds,
        CancellationToken cancellationToken);
}
