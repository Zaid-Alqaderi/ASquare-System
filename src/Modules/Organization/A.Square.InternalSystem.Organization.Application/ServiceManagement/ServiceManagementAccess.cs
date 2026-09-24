using A.Square.InternalSystem.Application.Abstractions;

namespace A.Square.InternalSystem.Organization.Application.ServiceManagement;

public static class ServiceManagementAccess
{
    public const string CeoRoleCode = "CEO";
    public const string HeadOfDepartmentRoleCode = "HeadOfDepartment";

    public static bool CanManageDepartment(CurrentEmployeeAuthorizationContext employee, Guid departmentId)
    {
        if (!string.Equals(employee.EmploymentStatus, "Active", StringComparison.Ordinal))
        {
            return false;
        }

        if (employee.Roles.Any(role =>
                string.Equals(role.RoleCode, CeoRoleCode, StringComparison.Ordinal)))
        {
            return true;
        }

        return employee.Roles.Any(role =>
            string.Equals(role.RoleCode, HeadOfDepartmentRoleCode, StringComparison.Ordinal) &&
            (role.ScopeDepartmentId ?? employee.ActiveDepartmentId) == departmentId);
    }
}
