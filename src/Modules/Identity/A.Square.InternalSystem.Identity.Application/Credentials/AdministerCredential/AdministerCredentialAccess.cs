using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Domain.Abstractions.Authorization;
using A.Square.InternalSystem.Organization.Domain;

namespace A.Square.InternalSystem.Identity.Application.Credentials.AdministerCredential;

/// <summary>
/// Who may suspend or restore another employee's credential, as the owner chose it for the administration route. The
/// caller must be an Active CEO or global Administration role holder. Only the CEO may suspend the CEO or a global
/// Administration holder, so an administrator cannot lock out the CEO or the other administrator; either may restore
/// them, so a locked-out CEO can always be recovered. Nobody suspends or restores their own credential.
/// </summary>
public static class AdministerCredentialAccess
{
    /// <summary>Role codes whose holders only the CEO may suspend.</summary>
    public static readonly IReadOnlyCollection<string> ProtectedRoleCodes = [RoleCodes.CEO, RoleCodes.Administration];

    public static bool CanAdminister(CurrentEmployeeAuthorizationContext actor) =>
        IsActive(actor) &&
        (actor.Roles.Any(role =>
             string.Equals(role.RoleCode, RoleCodes.CEO, StringComparison.Ordinal) ||
             (string.Equals(role.RoleCode, RoleCodes.Administration, StringComparison.Ordinal) &&
              role.ScopeDepartmentId is null)) ||
         actor.HasPermission(PermissionCodes.AccountSecurity.Administer));

    public static bool IsCeo(CurrentEmployeeAuthorizationContext actor) =>
        IsActive(actor) && actor.Roles.Any(role =>
            string.Equals(role.RoleCode, RoleCodes.CEO, StringComparison.Ordinal));

    private static bool IsActive(CurrentEmployeeAuthorizationContext actor) =>
        string.Equals(actor.EmploymentStatus, nameof(EmploymentStatus.Active), StringComparison.Ordinal);
}
