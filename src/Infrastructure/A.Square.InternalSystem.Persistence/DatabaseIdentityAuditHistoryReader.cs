using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.SharedAudit.Domain;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Persistence;

/// <summary>
/// Read side of <c>shared_audit_events</c> for the Secret Management "Audit History" screen. Like every module's
/// audit path (D-016) it is implemented in central Persistence, alongside <see cref="DatabaseIdentityAuditWriter"/>.
/// </summary>
public sealed class DatabaseIdentityAuditHistoryReader(InternalSystemDbContext database) : IIdentityAuditHistoryReader
{
    public async Task<IReadOnlyList<IdentityAuditHistoryEntry>> ListForResourceAsync(
        string resourceType,
        IReadOnlyCollection<Guid> resourceIds,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(resourceType);
        if (resourceIds.Count == 0)
        {
            return [];
        }

        return await database.SharedAuditEvents
            .Where(e => e.ResourceType == resourceType && e.ResourceId != null && resourceIds.Contains(e.ResourceId.Value))
            .OrderByDescending(e => e.OccurredAt)
            .Select(e => new IdentityAuditHistoryEntry(
                e.Id,
                e.OccurredAt,
                e.ActionCode,
                e.ActorKind,
                e.ActorEmployeeId,
                e.ActorSubjectId,
                e.Outcome == SharedAuditOutcomes.Denied))
            .ToListAsync(cancellationToken);
    }
}
