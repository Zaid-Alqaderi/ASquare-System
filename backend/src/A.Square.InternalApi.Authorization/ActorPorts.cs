namespace A.Square.InternalApi.Authorization;

public interface ICurrentActorAccessor
{
    ValueTask<InternalActor?> GetCurrentAsync(CancellationToken cancellationToken = default);
}

public interface IStaffDirectory
{
    ValueTask<StaffDirectoryEntry?> FindActiveAsync(
        Guid tenantId,
        Guid objectId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<StaffDirectoryEntry>> ListActiveAsync(
        CancellationToken cancellationToken = default);
}

public interface IStaffDirectoryStore : IStaffDirectory
{
    Task UpsertAsync(
        StaffDirectoryEntry entry,
        DateTimeOffset observedAt,
        CancellationToken cancellationToken = default);

    Task<int> DeactivateMissingAsync(
        IReadOnlySet<(Guid TenantId, Guid ObjectId)> activeKeys,
        DateTimeOffset observedAt,
        CancellationToken cancellationToken = default);
}

public interface IStaffDirectorySource
{
    Task<IReadOnlyList<StaffDirectoryEntry>> ReadActiveAsync(
        CancellationToken cancellationToken = default);
}

public sealed record StaffDirectorySyncResult(
    int Upserted,
    int Deactivated,
    DateTimeOffset ObservedAt,
    bool SourceAvailable,
    string? ErrorCode = null);

public interface IStaffDirectorySynchronizer
{
    Task<StaffDirectorySyncResult> SynchronizeAsync(
        CancellationToken cancellationToken = default);
}

public sealed class StaffDirectoryEntry
{
    private StaffDirectoryEntry(
        Guid tenantId,
        Guid objectId,
        string displayName,
        BusinessRole businessRole,
        IReadOnlySet<Guid> departmentIds,
        bool isAdministrationCommitteeMember)
    {
        TenantId = tenantId;
        ObjectId = objectId;
        DisplayName = displayName;
        BusinessRole = businessRole;
        DepartmentIds = departmentIds;
        IsAdministrationCommitteeMember = isAdministrationCommitteeMember;
    }

    public Guid TenantId { get; }

    public Guid ObjectId { get; }

    public string DisplayName { get; }

    public BusinessRole BusinessRole { get; }

    public IReadOnlySet<Guid> DepartmentIds { get; }

    public bool IsAdministrationCommitteeMember { get; }

    public static bool TryCreate(
        Guid tenantId,
        Guid objectId,
        string displayName,
        BusinessRole businessRole,
        IEnumerable<Guid> departmentIds,
        out StaffDirectoryEntry? entry,
        bool isAdministrationCommitteeMember = false)
    {
        ArgumentNullException.ThrowIfNull(departmentIds);

        var departments = departmentIds.ToHashSet();
        var valid = tenantId != Guid.Empty
            && objectId != Guid.Empty
            && !string.IsNullOrWhiteSpace(displayName)
            && displayName.Length <= 256
            && !displayName.Any(char.IsControl)
            && Enum.IsDefined(businessRole)
            && departments.All(id => id != Guid.Empty);

        entry = valid
            ? new StaffDirectoryEntry(
                tenantId,
                objectId,
                displayName,
                businessRole,
                departments,
                isAdministrationCommitteeMember)
            : null;
        return valid;
    }

    public static StaffDirectoryEntry CreateFromPersistence(
        Guid tenantId,
        Guid objectId,
        string displayName,
        BusinessRole businessRole,
        IEnumerable<Guid> departmentIds,
        bool isAdministrationCommitteeMember)
    {
        if (!TryCreate(
                tenantId,
                objectId,
                displayName,
                businessRole,
                departmentIds,
                out var entry,
                isAdministrationCommitteeMember))
        {
            throw new InvalidOperationException("The persisted staff directory row is invalid.");
        }

        return entry!;
    }
}

public sealed class UnavailableStaffDirectorySource : IStaffDirectorySource
{
    public Task<IReadOnlyList<StaffDirectoryEntry>> ReadActiveAsync(
        CancellationToken cancellationToken = default) =>
        Task.FromException<IReadOnlyList<StaffDirectoryEntry>>(
            new InvalidOperationException("The staff-directory source is not configured."));
}

public sealed class StaffDirectorySynchronizer(
    IStaffDirectoryStore store,
    IStaffDirectorySource source,
    TimeProvider timeProvider) : IStaffDirectorySynchronizer
{
    public async Task<StaffDirectorySyncResult> SynchronizeAsync(
        CancellationToken cancellationToken = default)
    {
        var observedAt = timeProvider.GetUtcNow();
        IReadOnlyList<StaffDirectoryEntry> entries;
        try
        {
            entries = await source.ReadActiveAsync(cancellationToken);
        }
        catch (InvalidOperationException)
        {
            return new(0, 0, observedAt, false, "ASQ-STAFF-DIRECTORY-SOURCE-UNAVAILABLE");
        }

        var keys = entries
            .Select(entry => (entry.TenantId, entry.ObjectId))
            .ToHashSet();
        foreach (var entry in entries)
        {
            await store.UpsertAsync(entry, observedAt, cancellationToken);
        }

        var deactivated = await store.DeactivateMissingAsync(keys, observedAt, cancellationToken);
        return new(entries.Count, deactivated, observedAt, true);
    }
}
