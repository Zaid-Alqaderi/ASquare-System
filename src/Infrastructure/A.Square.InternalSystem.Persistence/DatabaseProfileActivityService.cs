using A.Square.InternalSystem.Profiles.Application;
using A.Square.InternalSystem.SharedAudit.Domain;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Persistence;

/// <summary>
/// Reads the caller's own rows from <c>shared_audit_events</c> through <c>ix_shared_audit_events_actor_occurred</c>
/// (actor, occurred_at desc). Read-only: Shared Audit stays insert-only for every writer.
/// </summary>
public sealed class DatabaseProfileActivityService(InternalSystemDbContext database) : IProfileActivityService
{
    public async Task<ProfileActivityResult> ListForEmployeeAsync(
        Guid employeeId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        if (page < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(page), "Page must be at least 1.");
        }

        if (pageSize is < 1 or > ProfileActivityPaging.MaxPageSize)
        {
            throw new ArgumentOutOfRangeException(nameof(pageSize), "Page size is out of range.");
        }

        var rows = database.SharedAuditEvents
            .AsNoTracking()
            .Where(item =>
                item.ActorKind == SharedAuditActorKinds.Employee &&
                item.ActorEmployeeId == employeeId &&
                item.Outcome == SharedAuditOutcomes.Succeeded);

        var totalCount = await rows.CountAsync(cancellationToken);
        var items = await rows
            .OrderByDescending(item => item.OccurredAt)
            .ThenByDescending(item => item.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(item => new ProfileActivityItemDto(
                item.Id,
                item.OccurredAt,
                item.ModuleCode,
                item.ActionCode,
                item.ResourceType,
                item.ResourceId))
            .ToListAsync(cancellationToken);

        return new ProfileActivityResult(page, pageSize, totalCount, items);
    }
}
