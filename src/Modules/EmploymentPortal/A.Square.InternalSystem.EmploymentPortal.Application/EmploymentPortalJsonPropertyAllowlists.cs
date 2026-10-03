namespace A.Square.InternalSystem.EmploymentPortal.Application;

public static class EmploymentPortalJsonPropertyAllowlists
{
    public static readonly HashSet<string> CreateBody = new(StringComparer.Ordinal)
    {
        "employeeNumber",
        "displayName",
        "workEmail",
        "hiredAt",
        "jobTitle",
        "departmentId",
        "initialRoleAssignments",
        "reason",
    };

    public static readonly HashSet<string> RoleAssignment = new(StringComparer.Ordinal)
    {
        "roleCode",
        "scopeDepartmentId",
    };

    public static readonly HashSet<string> PatchBody = new(StringComparer.Ordinal)
    {
        "rowVersion",
        "displayName",
        "workEmail",
        "reason",
    };

    public static readonly HashSet<string> LifecycleBody = new(StringComparer.Ordinal)
    {
        "rowVersion",
        "reason",
    };

    public static readonly HashSet<string> ReactivateBody = new(StringComparer.Ordinal)
    {
        "rowVersion",
        "jobTitle",
        "departmentId",
        "roleAssignments",
        "reason",
    };

    public static readonly HashSet<string> PromoteBody = new(StringComparer.Ordinal)
    {
        "rowVersion",
        "jobTitle",
        "reason",
    };

    public static readonly HashSet<string> TransferBody = new(StringComparer.Ordinal)
    {
        "rowVersion",
        "departmentId",
        "reason",
    };

    public static readonly HashSet<string> AssignRoleBody = new(StringComparer.Ordinal)
    {
        "rowVersion",
        "roleCode",
        "scopeDepartmentId",
        "departmentId",
        "reason",
    };

    public static readonly HashSet<string> CommitteeAssignBody = new(StringComparer.Ordinal)
    {
        "rowVersion",
        "organizationalGroupId",
        "reason",
    };

    public static readonly HashSet<string> CommitteeCreateBody = new(StringComparer.Ordinal)
    {
        "code",
        "displayName",
        "description",
        "permissionCodes",
    };

    public static readonly HashSet<string> CommitteeUpdateBody = new(StringComparer.Ordinal)
    {
        "rowVersion",
        "displayName",
        "description",
    };

    public static readonly HashSet<string> CommitteeRowVersionBody = new(StringComparer.Ordinal)
    {
        "rowVersion",
    };

    public static readonly HashSet<string> CommitteePermissionsBody = new(StringComparer.Ordinal)
    {
        "rowVersion",
        "permissionCodes",
    };

    public static readonly HashSet<string> CommitteeMemberAddBody = new(StringComparer.Ordinal)
    {
        "employeeId",
        "reason",
    };

    public static readonly HashSet<string> CommitteeMemberRevokeBody = new(StringComparer.Ordinal)
    {
        "reason",
    };

    public static readonly HashSet<string> CeoHandoverBody = new(StringComparer.Ordinal)
    {
        "incomingEmployeeId",
        "outgoingRowVersion",
        "incomingRowVersion",
        "outgoingJobTitle",
        "outgoingDepartmentId",
        "outgoingRoleAssignments",
        "reason",
    };
}
