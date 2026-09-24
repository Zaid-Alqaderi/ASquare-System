using A.Square.InternalSystem.Application.Abstractions;

namespace A.Square.InternalSystem.Organization.Application.ServiceManagement;

/// <summary>
/// RBAC rule for services: the CEO, or the Head of the owning department.
/// </summary>
public static class ServiceManagementAccess
{
    public const string CeoRoleCode = "CEO";
    public const string HeadOfDepartmentRoleCode = "HeadOfDepartment";

    public static bool CanManageDepartment(CurrentEmployeeAuthorizationContext employee, Guid departmentId)
    {
        ArgumentNullException.ThrowIfNull(employee);

        if (!string.Equals(employee.EmploymentStatus, "Active", StringComparison.Ordinal))
        {
            return false;
        }

        return employee.Roles.Any(role =>
            string.Equals(role.RoleCode, CeoRoleCode, StringComparison.Ordinal)
            || (string.Equals(role.RoleCode, HeadOfDepartmentRoleCode, StringComparison.Ordinal)
                && (role.ScopeDepartmentId ?? employee.ActiveDepartmentId) == departmentId));
    }

    public static bool CanManageAnyDepartment(CurrentEmployeeAuthorizationContext employee)
    {
        ArgumentNullException.ThrowIfNull(employee);
        return string.Equals(employee.EmploymentStatus, "Active", StringComparison.Ordinal)
            && employee.Roles.Any(role =>
                string.Equals(role.RoleCode, CeoRoleCode, StringComparison.Ordinal)
                || string.Equals(role.RoleCode, HeadOfDepartmentRoleCode, StringComparison.Ordinal));
    }
}
