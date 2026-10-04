using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Domain.Abstractions.Authorization;
using A.Square.InternalSystem.Projects.Domain;

namespace A.Square.InternalSystem.Projects.Application;

/// <summary>
/// D-040 explicitly defers a ratified Projects authorization model ("Authorization for Projects is a later
/// decision"). This is a minimal, first-cut model needed to expose real endpoints at all: an active employee who is
/// CEO or global Administration may view and manage any project; anyone else must hold an active
/// <see cref="ProjectMember"/> row, and only a <see cref="ProjectMemberRoles.Manager"/> may mutate (rename, remove a
/// member, move a board card). A caller who cannot view a project gets the same 404 as one that does not exist.
/// </summary>
public static class ProjectsAuthorization
{
    public static bool IsActiveEmployee(CurrentEmployeeAuthorizationContext caller) =>
        string.Equals(caller.EmploymentStatus, "Active", StringComparison.Ordinal);

    public static bool IsCeoOrGlobalAdministration(CurrentEmployeeAuthorizationContext caller) =>
        caller.Roles.Any(role =>
            role.ScopeDepartmentId is null &&
            (string.Equals(role.RoleCode, RoleCodes.CEO, StringComparison.Ordinal) ||
             string.Equals(role.RoleCode, RoleCodes.Administration, StringComparison.Ordinal)));

    public static bool CanViewAll(CurrentEmployeeAuthorizationContext caller) =>
        IsActiveEmployee(caller) &&
        (IsCeoOrGlobalAdministration(caller) ||
         caller.HasPermission(PermissionCodes.Projects.ViewAll) ||
         caller.HasPermission(PermissionCodes.Projects.ManageAll));

    public static bool CanManageAll(CurrentEmployeeAuthorizationContext caller) =>
        IsActiveEmployee(caller) &&
        (IsCeoOrGlobalAdministration(caller) || caller.HasPermission(PermissionCodes.Projects.ManageAll));

    public static IReadOnlySet<Guid> HeadDepartmentIds(CurrentEmployeeAuthorizationContext caller) =>
        caller.Roles
            .Where(role =>
                string.Equals(role.RoleCode, RoleCodes.HeadOfDepartment, StringComparison.Ordinal) &&
                role.ScopeDepartmentId is not null)
            .Select(role => role.ScopeDepartmentId!.Value)
            .ToHashSet();

    public static bool CanCreate(CurrentEmployeeAuthorizationContext caller, Guid? departmentId) =>
        CanManageAll(caller) ||
        (IsActiveEmployee(caller) && departmentId is Guid scopedDepartmentId &&
         HeadDepartmentIds(caller).Contains(scopedDepartmentId));

    public static bool CanView(CurrentEmployeeAuthorizationContext caller, ProjectMember? membership)
    {
        if (!IsActiveEmployee(caller))
        {
            return false;
        }

        return CanViewAll(caller) || membership is not null;
    }

    public static bool CanManage(CurrentEmployeeAuthorizationContext caller, ProjectMember? membership)
    {
        if (!IsActiveEmployee(caller))
        {
            return false;
        }

        if (CanManageAll(caller))
        {
            return true;
        }

        return membership is not null && string.Equals(membership.Role, ProjectMemberRoles.Manager, StringComparison.Ordinal);
    }
}
