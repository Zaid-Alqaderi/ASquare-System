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

public sealed class StaffDirectoryEntry
{
    private StaffDirectoryEntry(
        Guid tenantId,
        Guid objectId,
        string displayName,
        BusinessRole businessRole,
        IReadOnlySet<Guid> departmentIds)
    {
        TenantId = tenantId;
        ObjectId = objectId;
        DisplayName = displayName;
        BusinessRole = businessRole;
        DepartmentIds = departmentIds;
    }

    public Guid TenantId { get; }

    public Guid ObjectId { get; }

    public string DisplayName { get; }

    public BusinessRole BusinessRole { get; }

    public IReadOnlySet<Guid> DepartmentIds { get; }

    public static bool TryCreate(
        Guid tenantId,
        Guid objectId,
        string displayName,
        BusinessRole businessRole,
        IEnumerable<Guid> departmentIds,
        out StaffDirectoryEntry? entry)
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
                departments)
            : null;
        return valid;
    }
}
