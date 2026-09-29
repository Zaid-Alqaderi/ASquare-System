using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Domain.Abstractions.Authorization;

namespace A.Square.InternalSystem.Website.Cms.Application;

public static class CmsContentAccess
{
    public static bool CanEditWebsiteContent(CurrentEmployeeAuthorizationContext employee) =>
        HasBaselineAccess(employee) || employee.HasPermission(PermissionCodes.Cms.Edit);

    public static bool CanPublishWebsiteContent(CurrentEmployeeAuthorizationContext employee) =>
        HasBaselineAccess(employee) || employee.HasPermission(PermissionCodes.Cms.Publish);

    public static bool CanAccessWebsiteContent(CurrentEmployeeAuthorizationContext employee) =>
        CanEditWebsiteContent(employee) || CanPublishWebsiteContent(employee);

    private static bool HasBaselineAccess(CurrentEmployeeAuthorizationContext employee)
    {
        if (!string.Equals(employee.EmploymentStatus, "Active", StringComparison.Ordinal))
        {
            return false;
        }

        return employee.Roles.Any(role =>
            string.Equals(role.RoleCode, RoleCodes.CEO, StringComparison.Ordinal) ||
            (string.Equals(role.RoleCode, RoleCodes.Administration, StringComparison.Ordinal) &&
             role.ScopeDepartmentId is null));
    }
}
