namespace A.Square.InternalApi.Authorization;

public sealed class InternalActor
{
    private InternalActor(
        Guid tenantId,
        Guid objectId,
        string? displayNameSnapshot,
        BusinessRole businessRole,
        IReadOnlySet<Guid> departmentIds,
        IReadOnlyList<WorkflowCapabilityScope> workflowScopes)
    {
        TenantId = tenantId;
        ObjectId = objectId;
        DisplayNameSnapshot = displayNameSnapshot;
        BusinessRole = businessRole;
        DepartmentIds = departmentIds;
        WorkflowScopes = workflowScopes;
    }

    public Guid TenantId { get; }

    public Guid ObjectId { get; }

    public string? DisplayNameSnapshot { get; }

    public BusinessRole BusinessRole { get; }

    public IReadOnlySet<Guid> DepartmentIds { get; }

    public IReadOnlyList<WorkflowCapabilityScope> WorkflowScopes { get; }

    public static bool TryCreate(
        Guid tenantId,
        Guid objectId,
        string? displayNameSnapshot,
        BusinessRole businessRole,
        IEnumerable<Guid> departmentIds,
        IEnumerable<WorkflowCapabilityScope> workflowScopes,
        out InternalActor? actor)
    {
        ArgumentNullException.ThrowIfNull(departmentIds);
        ArgumentNullException.ThrowIfNull(workflowScopes);

        var departments = departmentIds.ToHashSet();
        var scopes = workflowScopes.ToArray();
        var valid = tenantId != Guid.Empty
            && objectId != Guid.Empty
            && Enum.IsDefined(businessRole)
            && departments.All(id => id != Guid.Empty)
            && scopes.All(scope =>
                Enum.IsDefined(scope.ApplicationRole)
                && scope.DepartmentId != Guid.Empty
                && scope.ScopeGroupId != Guid.Empty)
            && scopes.Distinct().Count() == scopes.Length
            && (displayNameSnapshot is null
                || displayNameSnapshot.Length <= 256
                && !displayNameSnapshot.Any(char.IsControl));

        actor = valid
            ? new InternalActor(
                tenantId,
                objectId,
                displayNameSnapshot,
                businessRole,
                departments,
                scopes)
            : null;
        return valid;
    }
}
