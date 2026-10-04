using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Domain.Abstractions.Authorization;

namespace A.Square.InternalSystem.TaskManagement.Application;

public static class TaskManagementAuthorization
{
    public const string AdministrationCommitteeGroupCode = OrganizationalGroupCodes.AdministrationCommittee;

    public static bool IsActive(CurrentEmployeeAuthorizationContext caller) =>
        string.Equals(caller.EmploymentStatus, "Active", StringComparison.Ordinal);

    public static bool IsCeo(CurrentEmployeeAuthorizationContext caller) =>
        caller.Roles.Any(role => string.Equals(role.RoleCode, RoleCodes.CEO, StringComparison.Ordinal));

    public static bool IsGlobalAdministration(CurrentEmployeeAuthorizationContext caller) =>
        caller.Roles.Any(role =>
            string.Equals(role.RoleCode, RoleCodes.Administration, StringComparison.Ordinal) &&
            role.ScopeDepartmentId is null);

    public static bool IsAdministrationCommitteeMember(CurrentEmployeeAuthorizationContext caller) =>
        caller.OrganizationalGroups.Any(group =>
            string.Equals(group.GroupCode, AdministrationCommitteeGroupCode, StringComparison.Ordinal));

    public static IReadOnlySet<Guid> GetActiveHeadDepartmentIds(CurrentEmployeeAuthorizationContext caller)
    {
        var ids = caller.Roles
            .Where(role =>
                string.Equals(role.RoleCode, RoleCodes.HeadOfDepartment, StringComparison.Ordinal) &&
                role.ScopeDepartmentId is Guid departmentId &&
                departmentId != Guid.Empty)
            .Select(role => role.ScopeDepartmentId!.Value)
            .ToHashSet();
        return ids;
    }

    public static bool CanViewAllTasks(CurrentEmployeeAuthorizationContext caller) =>
        IsActive(caller) &&
        (IsCeo(caller) || IsGlobalAdministration(caller) || caller.HasPermission(PermissionCodes.Tasks.ViewAll));

    public static bool CanCreateAsManager(CurrentEmployeeAuthorizationContext caller) =>
        IsActive(caller) &&
        (IsCeo(caller) ||
         IsGlobalAdministration(caller) ||
         GetActiveHeadDepartmentIds(caller).Count > 0 ||
         caller.HasPermission(PermissionCodes.Tasks.AssignAny));

    public static bool CanAssignAnyActiveEmployee(CurrentEmployeeAuthorizationContext caller) =>
        IsActive(caller) &&
        (IsCeo(caller) || IsGlobalAdministration(caller) || caller.HasPermission(PermissionCodes.Tasks.AssignAny));

    public static bool CanViewTask(
        CurrentEmployeeAuthorizationContext caller,
        Guid createdByEmployeeId,
        IReadOnlyCollection<(Guid AssigneeEmployeeId, Guid? DepartmentSnapshot)> assignments)
    {
        _ = createdByEmployeeId;
        if (!IsActive(caller))
        {
            return false;
        }

        if (CanViewAllTasks(caller))
        {
            return true;
        }

        if (assignments.Any(assignment => assignment.AssigneeEmployeeId == caller.EmployeeId))
        {
            return true;
        }

        var headScope = GetActiveHeadDepartmentIds(caller);
        if (headScope.Count == 0)
        {
            return false;
        }

        return assignments.Any(assignment =>
            assignment.DepartmentSnapshot is Guid departmentId &&
            headScope.Contains(departmentId));
    }

    public static bool CanManageTask(
        CurrentEmployeeAuthorizationContext caller,
        IReadOnlyCollection<Guid?> departmentSnapshots)
    {
        if (!IsActive(caller))
        {
            return false;
        }

        if (IsCeo(caller) || IsGlobalAdministration(caller))
        {
            return true;
        }

        var headScope = GetActiveHeadDepartmentIds(caller);
        if (headScope.Count == 0 || departmentSnapshots.Count == 0)
        {
            return false;
        }

        return departmentSnapshots.All(snapshot =>
            snapshot is Guid departmentId && headScope.Contains(departmentId));
    }

    public static bool CanCancelTask(
        CurrentEmployeeAuthorizationContext caller,
        Guid createdByEmployeeId) =>
        IsActive(caller) &&
        (IsCeo(caller) || createdByEmployeeId == caller.EmployeeId);

    public static bool CanTransitionOwnAssignment(
        CurrentEmployeeAuthorizationContext caller,
        Guid assigneeEmployeeId) =>
        IsActive(caller) && caller.EmployeeId == assigneeEmployeeId;
}
