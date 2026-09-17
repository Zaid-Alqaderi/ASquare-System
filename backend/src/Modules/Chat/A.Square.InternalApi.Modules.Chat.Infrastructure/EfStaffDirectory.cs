using A.Square.InternalApi.Authorization;
using A.Square.InternalApi.Modules.Chat.Application;
using A.Square.InternalApi.Modules.Chat.Domain;
using A.Square.InternalApi.Persistence;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalApi.Modules.Chat.Infrastructure;

internal sealed class EfStaffDirectory(InternalSystemDbContext db) : IStaffDirectoryStore
{
    public async ValueTask<StaffDirectoryEntry?> FindActiveAsync(
        Guid tenantId,
        Guid objectId,
        CancellationToken cancellationToken = default)
    {
        var row = await db.Set<StaffDirectoryEntryEntity>()
            .AsNoTracking()
            .SingleOrDefaultAsync(
                entry => entry.TenantId == tenantId
                    && entry.ObjectId == objectId
                    && entry.IsActive,
                cancellationToken);
        return row is null ? null : ToDomain(row);
    }

    public async Task<IReadOnlyList<StaffDirectoryEntry>> ListActiveAsync(
        CancellationToken cancellationToken = default)
    {
        var rows = await db.Set<StaffDirectoryEntryEntity>()
            .AsNoTracking()
            .Where(entry => entry.IsActive)
            .OrderBy(entry => entry.DisplayName)
            .ThenBy(entry => entry.ObjectId)
            .ToListAsync(cancellationToken);
        return rows.Select(ToDomain).ToArray();
    }

    public async Task UpsertAsync(
        StaffDirectoryEntry entry,
        DateTimeOffset observedAt,
        CancellationToken cancellationToken = default)
    {
        var row = await db.Set<StaffDirectoryEntryEntity>()
            .SingleOrDefaultAsync(
                current => current.TenantId == entry.TenantId
                    && current.ObjectId == entry.ObjectId,
                cancellationToken);
        if (row is null)
        {
            db.Add(new StaffDirectoryEntryEntity
            {
                TenantId = entry.TenantId,
                ObjectId = entry.ObjectId,
                DisplayName = entry.DisplayName,
                BusinessRole = entry.BusinessRole.ToString(),
                DepartmentIds = entry.DepartmentIds.ToArray(),
                IsAdministrationCommitteeMember = entry.IsAdministrationCommitteeMember,
                IsActive = true,
                CreatedAt = observedAt,
                UpdatedAt = observedAt,
            });
        }
        else
        {
            row.DisplayName = entry.DisplayName;
            row.BusinessRole = entry.BusinessRole.ToString();
            row.DepartmentIds = entry.DepartmentIds.ToArray();
            row.IsAdministrationCommitteeMember = entry.IsAdministrationCommitteeMember;
            row.IsActive = true;
            row.UpdatedAt = observedAt;
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<int> DeactivateMissingAsync(
        IReadOnlySet<(Guid TenantId, Guid ObjectId)> activeKeys,
        DateTimeOffset observedAt,
        CancellationToken cancellationToken = default)
    {
        var rows = await db.Set<StaffDirectoryEntryEntity>()
            .Where(entry => entry.IsActive)
            .ToListAsync(cancellationToken);
        var changed = 0;
        foreach (var row in rows)
        {
            if (activeKeys.Contains((row.TenantId, row.ObjectId)))
            {
                continue;
            }

            row.IsActive = false;
            row.UpdatedAt = observedAt;
            changed++;
        }

        if (changed > 0)
        {
            await db.SaveChangesAsync(cancellationToken);
        }

        return changed;
    }

    private static StaffDirectoryEntry ToDomain(StaffDirectoryEntryEntity row) =>
        StaffDirectoryEntry.CreateFromPersistence(
            row.TenantId,
            row.ObjectId,
            row.DisplayName,
            Enum.Parse<BusinessRole>(row.BusinessRole, ignoreCase: false),
            row.DepartmentIds,
            row.IsAdministrationCommitteeMember);
}
