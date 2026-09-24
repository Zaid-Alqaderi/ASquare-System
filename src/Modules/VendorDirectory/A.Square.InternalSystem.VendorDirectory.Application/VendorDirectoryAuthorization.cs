using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Domain.Abstractions;

namespace A.Square.InternalSystem.VendorDirectory.Application;

public static class VendorDirectoryKnownIds
{
    public static readonly Guid EventsDepartmentId = WellKnownDepartmentIds.Events;
}

public static class VendorDirectoryAuthorization
{
    public const string CeoRoleCode = "CEO";
    public const string HeadOfDepartmentRoleCode = "HeadOfDepartment";
    public const string AdministrationCommitteeGroupCode = "ADMINISTRATION_COMMITTEE";
    public const string EventsDepartmentCode = "EVENTS";

    public static bool IsCeo(CurrentEmployeeAuthorizationContext caller) =>
        caller.Roles.Any(role =>
            string.Equals(role.RoleCode, CeoRoleCode, StringComparison.Ordinal));

    public static bool IsEventsEmployee(CurrentEmployeeAuthorizationContext caller) =>
        caller.ActiveDepartmentId == VendorDirectoryKnownIds.EventsDepartmentId;

    public static bool IsEventsHead(CurrentEmployeeAuthorizationContext caller) =>
        caller.Roles.Any(role =>
            string.Equals(role.RoleCode, HeadOfDepartmentRoleCode, StringComparison.Ordinal) &&
            role.ScopeDepartmentId == VendorDirectoryKnownIds.EventsDepartmentId);

    public static bool IsAdministrationCommitteeMember(CurrentEmployeeAuthorizationContext caller) =>
        caller.OrganizationalGroups.Any(group =>
            string.Equals(group.GroupCode, AdministrationCommitteeGroupCode, StringComparison.Ordinal));

    public static bool CanView(CurrentEmployeeAuthorizationContext caller) =>
        string.Equals(caller.EmploymentStatus, "Active", StringComparison.Ordinal) &&
        (IsCeo(caller) ||
         IsEventsEmployee(caller) ||
         IsEventsHead(caller) ||
         IsAdministrationCommitteeMember(caller));

    public static bool CanManage(CurrentEmployeeAuthorizationContext caller) =>
        string.Equals(caller.EmploymentStatus, "Active", StringComparison.Ordinal) &&
        (IsCeo(caller) || IsEventsHead(caller));
}
