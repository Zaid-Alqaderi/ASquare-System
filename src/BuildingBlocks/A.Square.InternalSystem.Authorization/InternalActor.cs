namespace A.Square.InternalSystem.Authorization;

public sealed class InternalActor
{
    private InternalActor(
        Guid employeeId,
        Guid tenantId,
        Guid objectId,
        string? displayNameSnapshot,
        BusinessRole businessRole,
        IReadOnlySet<Guid> departmentIds,
        IReadOnlyList<WorkflowCapabilityScope> workflowScopes,
        bool isAdministrationCommitteeMember)
    {
        EmployeeId = employeeId;
        TenantId = tenantId;
        ObjectId = objectId;
        DisplayNameSnapshot = displayNameSnapshot;
        BusinessRole = businessRole;
        DepartmentIds = departmentIds;
        WorkflowScopes = workflowScopes;
        IsAdministrationCommitteeMember = isAdministrationCommitteeMember;
    }

    public Guid EmployeeId { get; }

    public Guid TenantId { get; }

    public Guid ObjectId { get; }

    public string? DisplayNameSnapshot { get; }

    public BusinessRole BusinessRole { get; }

    public IReadOnlySet<Guid> DepartmentIds { get; }

    public IReadOnlyList<WorkflowCapabilityScope> WorkflowScopes { get; }

    public bool IsAdministrationCommitteeMember { get; }

    public static bool TryCreate(
        Guid employeeId,
        Guid tenantId,
        Guid objectId,
        string? displayNameSnapshot,
        BusinessRole businessRole,
        IEnumerable<Guid> departmentIds,
        IEnumerable<WorkflowCapabilityScope> workflowScopes,
        out InternalActor? actor,
        bool isAdministrationCommitteeMember = false)
    {
        ArgumentNullException.ThrowIfNull(departmentIds);
        ArgumentNullException.ThrowIfNull(workflowScopes);

        var departments = departmentIds.ToHashSet();
        var scopes = workflowScopes.ToArray();
        var valid = employeeId != Guid.Empty
            && tenantId != Guid.Empty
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
                employeeId,
                tenantId,
                objectId,
                displayNameSnapshot,
                businessRole,
                departments,
                scopes,
                isAdministrationCommitteeMember)
            : null;
        return valid;
    }
}
