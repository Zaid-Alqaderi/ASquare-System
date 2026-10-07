using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Domain.Abstractions;
using A.Square.InternalSystem.Domain.Abstractions.Authorization;

namespace A.Square.InternalSystem.VendorDirectory.Application;

public static class VendorDirectoryKnownIds
{
    public static readonly Guid ItSolutionsDepartmentId = WellKnownDepartmentIds.ItSolutions;
    public static readonly Guid MarketingDepartmentId = WellKnownDepartmentIds.Marketing;
    public static readonly Guid EventsDepartmentId = WellKnownDepartmentIds.Events;
}

public static class VendorDirectoryAuthorization
{
    public const string AdministrationCommitteeGroupCode = OrganizationalGroupCodes.AdministrationCommittee;
    public const string ItSolutionsDepartmentCode = "IT_SOLUTIONS";
    public const string MarketingDepartmentCode = "MARKETING";
    public const string EventsDepartmentCode = "EVENTS";

    /// <summary>
    /// The three departmental vendor directories (one per HoD). CEO and Administration may switch between all of
    /// them; a Head of Department (or that department's employees) only ever sees their own.
    /// </summary>
    public static readonly IReadOnlyList<VendorDepartmentDto> ManagedDepartments =
    [
        new VendorDepartmentDto(VendorDirectoryKnownIds.ItSolutionsDepartmentId, ItSolutionsDepartmentCode, "IT"),
        new VendorDepartmentDto(VendorDirectoryKnownIds.MarketingDepartmentId, MarketingDepartmentCode, "Marketing"),
        new VendorDepartmentDto(VendorDirectoryKnownIds.EventsDepartmentId, EventsDepartmentCode, "Event Planning"),
    ];

    public static bool IsManagedDepartment(Guid departmentId) =>
        ManagedDepartments.Any(department => department.Id == departmentId);

    public static bool IsCeo(CurrentEmployeeAuthorizationContext caller) =>
        caller.Roles.Any(role =>
            string.Equals(role.RoleCode, RoleCodes.CEO, StringComparison.Ordinal));

    public static bool IsGlobalAdministration(CurrentEmployeeAuthorizationContext caller) =>
        caller.Roles.Any(role =>
            string.Equals(role.RoleCode, RoleCodes.Administration, StringComparison.Ordinal) &&
            role.ScopeDepartmentId is null);

    public static bool IsAdministrationCommitteeMember(CurrentEmployeeAuthorizationContext caller) =>
        caller.OrganizationalGroups.Any(group =>
            string.Equals(group.GroupCode, AdministrationCommitteeGroupCode, StringComparison.Ordinal));

    public static bool IsDepartmentEmployee(CurrentEmployeeAuthorizationContext caller, Guid departmentId) =>
        caller.ActiveDepartmentId == departmentId;

    public static bool IsDepartmentHead(CurrentEmployeeAuthorizationContext caller, Guid departmentId) =>
        caller.Roles.Any(role =>
            string.Equals(role.RoleCode, RoleCodes.HeadOfDepartment, StringComparison.Ordinal) &&
            role.ScopeDepartmentId == departmentId);

    /// <summary>CEO, global (unscoped) Administration and active Administration Committee members see every department.</summary>
    private static bool HasOverallAccess(CurrentEmployeeAuthorizationContext caller) =>
        IsCeo(caller) || IsGlobalAdministration(caller) || IsAdministrationCommitteeMember(caller);

    private static bool HasPermissionBasedView(CurrentEmployeeAuthorizationContext caller) =>
        caller.HasPermission(PermissionCodes.Vendors.View) ||
        caller.HasPermission(PermissionCodes.Vendors.Open) ||
        caller.HasPermission(PermissionCodes.Vendors.Edit);

    private static bool HasBaselineView(CurrentEmployeeAuthorizationContext caller, Guid departmentId) =>
        string.Equals(caller.EmploymentStatus, "Active", StringComparison.Ordinal) &&
        (HasOverallAccess(caller) ||
         IsDepartmentEmployee(caller, departmentId) ||
         IsDepartmentHead(caller, departmentId));

    public static bool CanView(CurrentEmployeeAuthorizationContext caller, Guid departmentId) =>
        HasBaselineView(caller, departmentId) || HasPermissionBasedView(caller);

    public static bool CanOpen(CurrentEmployeeAuthorizationContext caller, Guid departmentId) =>
        HasBaselineView(caller, departmentId) ||
        caller.HasPermission(PermissionCodes.Vendors.Open) ||
        caller.HasPermission(PermissionCodes.Vendors.Edit);

    public static bool CanManage(CurrentEmployeeAuthorizationContext caller, Guid departmentId) =>
        (string.Equals(caller.EmploymentStatus, "Active", StringComparison.Ordinal) &&
         (IsCeo(caller) || IsGlobalAdministration(caller) || IsDepartmentHead(caller, departmentId))) ||
        caller.HasPermission(PermissionCodes.Vendors.Edit);

    /// <summary>Only the departmental directories the caller may at least view (for the sidebar/capabilities endpoint).</summary>
    public static IReadOnlyList<VendorDepartmentCapabilitiesDto> GetDepartmentCapabilities(
        CurrentEmployeeAuthorizationContext caller) =>
        ManagedDepartments
            .Select(department => new VendorDepartmentCapabilitiesDto(
                department.Id,
                department.Code,
                department.Label,
                CanView(caller, department.Id),
                CanOpen(caller, department.Id),
                CanManage(caller, department.Id)))
            .Where(capabilities => capabilities.CanView)
            .ToArray();
}
