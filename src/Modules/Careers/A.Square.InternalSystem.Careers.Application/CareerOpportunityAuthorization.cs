using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Domain.Abstractions.Authorization;

namespace A.Square.InternalSystem.Careers.Application;

public static class CareerOpportunityAuthorization
{
    public static bool IsActive(CurrentEmployeeAuthorizationContext caller) =>
        string.Equals(caller.EmploymentStatus, "Active", StringComparison.Ordinal);

    public static bool IsCeo(CurrentEmployeeAuthorizationContext caller) =>
        IsActive(caller) && caller.Roles.Any(role =>
            string.Equals(role.RoleCode, RoleCodes.CEO, StringComparison.Ordinal));

    public static bool IsGlobalAdministration(CurrentEmployeeAuthorizationContext caller) =>
        IsActive(caller) && caller.Roles.Any(role =>
            string.Equals(role.RoleCode, RoleCodes.Administration, StringComparison.Ordinal) &&
            role.ScopeDepartmentId is null);

    public static bool CanManageAllDepartments(CurrentEmployeeAuthorizationContext caller) =>
        IsActive(caller) &&
        (IsCeo(caller) ||
         IsGlobalAdministration(caller) ||
         caller.HasPermission(PermissionCodes.Careers.ManageAll));

    public static bool CanManageDepartment(CurrentEmployeeAuthorizationContext caller, Guid departmentId)
    {
        if (!IsActive(caller) || departmentId == Guid.Empty)
        {
            return false;
        }

        if (CanManageAllDepartments(caller))
        {
            return true;
        }

        return caller.ActiveDepartmentId == departmentId &&
            caller.Roles.Any(role =>
                string.Equals(role.RoleCode, RoleCodes.HeadOfDepartment, StringComparison.Ordinal) &&
                role.ScopeDepartmentId == departmentId);
    }
}
