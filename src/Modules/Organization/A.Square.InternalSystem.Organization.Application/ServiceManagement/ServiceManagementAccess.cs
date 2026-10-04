using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Domain.Abstractions.Authorization;

namespace A.Square.InternalSystem.Organization.Application.ServiceManagement;

public static class ServiceManagementAccess
{
    public static bool CanManageDepartment(CurrentEmployeeAuthorizationContext employee, Guid departmentId)
    {
        if (!string.Equals(employee.EmploymentStatus, "Active", StringComparison.Ordinal))
        {
            return false;
        }

        if (employee.Roles.Any(role =>
                string.Equals(role.RoleCode, RoleCodes.CEO, StringComparison.Ordinal)) ||
            employee.HasPermission(PermissionCodes.Services.ManageAll))
        {
            return true;
        }

        return employee.Roles.Any(role =>
            string.Equals(role.RoleCode, RoleCodes.HeadOfDepartment, StringComparison.Ordinal) &&
            (role.ScopeDepartmentId ?? employee.ActiveDepartmentId) == departmentId);
    }
}
