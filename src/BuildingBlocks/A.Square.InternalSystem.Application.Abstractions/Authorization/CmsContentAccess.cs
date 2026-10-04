using A.Square.InternalSystem.Domain.Abstractions.Authorization;

namespace A.Square.InternalSystem.Application.Abstractions;

/// <summary>
/// Website / CMS authorization rules shared by the Main Website panel and CMS content APIs.
/// Mirrors the System frontend guards in <c>authorization.ts</c>
/// (<c>canAccessWebsites</c>, <c>canAccessCms</c>).
/// </summary>
public static class CmsContentAccess
{
    /// <summary>Matches frontend <c>canAccessCms</c>: CEO, global Administration, Cms.Edit, or Cms.Publish.</summary>
    public static bool CanEditWebsiteContent(CurrentEmployeeAuthorizationContext employee) =>
        HasBaselineAccess(employee) || employee.HasPermission(PermissionCodes.Cms.Edit);

    public static bool CanPublishWebsiteContent(CurrentEmployeeAuthorizationContext employee) =>
        HasBaselineAccess(employee) || employee.HasPermission(PermissionCodes.Cms.Publish);

    public static bool CanAccessWebsiteContent(CurrentEmployeeAuthorizationContext employee) =>
        CanEditWebsiteContent(employee) || CanPublishWebsiteContent(employee);

    /// <summary>Matches frontend <c>canAccessCms</c> (Open CMS issuance).</summary>
    public static bool CanIssueCmsAccess(CurrentEmployeeAuthorizationContext employee) =>
        CanAccessWebsiteContent(employee);

    /// <summary>
    /// Matches frontend <c>canAccessWebsites</c>: CEO or company-wide Administration only
    /// (settings + API client; no grantable CMS permission).
    /// </summary>
    public static bool CanManageWebsiteSettings(CurrentEmployeeAuthorizationContext employee) =>
        HasBaselineAccess(employee);

    /// <summary>Alias for panel surfaces gated like the Websites page (settings, API client).</summary>
    public static bool CanManageWebsitePanel(CurrentEmployeeAuthorizationContext employee) =>
        CanManageWebsiteSettings(employee);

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
