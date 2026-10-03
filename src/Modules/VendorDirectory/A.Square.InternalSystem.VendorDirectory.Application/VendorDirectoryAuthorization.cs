using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Domain.Abstractions;
using A.Square.InternalSystem.Domain.Abstractions.Authorization;

namespace A.Square.InternalSystem.VendorDirectory.Application;

public static class VendorDirectoryKnownIds
{
    public static readonly Guid EventsDepartmentId = WellKnownDepartmentIds.Events;
}

public static class VendorDirectoryAuthorization
{
    public const string AdministrationCommitteeGroupCode = OrganizationalGroupCodes.AdministrationCommittee;
    public const string EventsDepartmentCode = "EVENTS";

    public static bool IsCeo(CurrentEmployeeAuthorizationContext caller) =>
        caller.Roles.Any(role =>
            string.Equals(role.RoleCode, RoleCodes.CEO, StringComparison.Ordinal));

    public static bool IsGlobalAdministration(CurrentEmployeeAuthorizationContext caller) =>
        caller.Roles.Any(role =>
            string.Equals(role.RoleCode, RoleCodes.Administration, StringComparison.Ordinal) &&
            role.ScopeDepartmentId is null);

    public static bool IsEventsEmployee(CurrentEmployeeAuthorizationContext caller) =>
        caller.ActiveDepartmentId == VendorDirectoryKnownIds.EventsDepartmentId;

    public static bool IsEventsHead(CurrentEmployeeAuthorizationContext caller) =>
        caller.Roles.Any(role =>
            string.Equals(role.RoleCode, RoleCodes.HeadOfDepartment, StringComparison.Ordinal) &&
            role.ScopeDepartmentId == VendorDirectoryKnownIds.EventsDepartmentId);

    public static bool IsAdministrationCommitteeMember(CurrentEmployeeAuthorizationContext caller) =>
        caller.OrganizationalGroups.Any(group =>
            string.Equals(group.GroupCode, AdministrationCommitteeGroupCode, StringComparison.Ordinal));

    private static bool HasBaselineView(CurrentEmployeeAuthorizationContext caller) =>
        string.Equals(caller.EmploymentStatus, "Active", StringComparison.Ordinal) &&
        (IsCeo(caller) ||
         IsGlobalAdministration(caller) ||
         IsEventsEmployee(caller) ||
         IsEventsHead(caller) ||
         IsAdministrationCommitteeMember(caller));

    public static bool CanView(CurrentEmployeeAuthorizationContext caller) =>
        HasBaselineView(caller) ||
        caller.HasPermission(PermissionCodes.Vendors.View) ||
        caller.HasPermission(PermissionCodes.Vendors.Open) ||
        caller.HasPermission(PermissionCodes.Vendors.Edit);

    public static bool CanOpen(CurrentEmployeeAuthorizationContext caller) =>
        HasBaselineView(caller) ||
        caller.HasPermission(PermissionCodes.Vendors.Open) ||
        caller.HasPermission(PermissionCodes.Vendors.Edit);

    public static bool CanManage(CurrentEmployeeAuthorizationContext caller) =>
        (string.Equals(caller.EmploymentStatus, "Active", StringComparison.Ordinal) &&
         (IsCeo(caller) || IsGlobalAdministration(caller) || IsEventsHead(caller))) ||
        caller.HasPermission(PermissionCodes.Vendors.Edit);
}
