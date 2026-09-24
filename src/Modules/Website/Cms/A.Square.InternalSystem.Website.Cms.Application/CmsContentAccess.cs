using A.Square.InternalSystem.Application.Abstractions;

namespace A.Square.InternalSystem.Website.Cms.Application;

public static class CmsContentAccess
{
    public const string CeoRoleCode = "CEO";
    public const string AdministrationRoleCode = "Administration";

    public static bool CanEditWebsiteContent(CurrentEmployeeAuthorizationContext employee)
    {
        if (!string.Equals(employee.EmploymentStatus, "Active", StringComparison.Ordinal))
        {
            return false;
        }

        return employee.Roles.Any(role =>
            string.Equals(role.RoleCode, CeoRoleCode, StringComparison.Ordinal) ||
            (string.Equals(role.RoleCode, AdministrationRoleCode, StringComparison.Ordinal) &&
             role.ScopeDepartmentId is null));
    }
}
