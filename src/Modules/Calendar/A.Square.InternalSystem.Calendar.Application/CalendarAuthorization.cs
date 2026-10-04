using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Calendar.Domain;
using A.Square.InternalSystem.Domain.Abstractions.Authorization;

namespace A.Square.InternalSystem.Calendar.Application;

public static class CalendarAuthorization
{
    public const string AdministrationCommitteeGroupCode = OrganizationalGroupCodes.AdministrationCommittee;

    public static bool IsCeo(CurrentEmployeeAuthorizationContext caller) =>
        caller.Roles.Any(role =>
            string.Equals(role.RoleCode, RoleCodes.CEO, StringComparison.Ordinal));

    public static bool HasActiveAdministrationRole(CurrentEmployeeAuthorizationContext caller) =>
        caller.Roles.Any(role =>
            string.Equals(role.RoleCode, RoleCodes.Administration, StringComparison.Ordinal));

    public static bool IsActiveAdministrationCommitteeMember(CurrentEmployeeAuthorizationContext caller) =>
        caller.OrganizationalGroups.Any(group =>
            string.Equals(group.GroupCode, AdministrationCommitteeGroupCode, StringComparison.Ordinal));

    public static bool CanManageAnyProject(CurrentEmployeeAuthorizationContext caller) =>
        HasActiveAdministrationRole(caller) || caller.HasPermission(PermissionCodes.Calendar.ProjectsManage);

    public static bool CanViewClientMeetings(CurrentEmployeeAuthorizationContext caller) =>
        IsActiveAdministrationCommitteeMember(caller) || caller.HasPermission(PermissionCodes.Calendar.ClientMeetingsView);

    public static bool IsHeadOfDepartment(
        CurrentEmployeeAuthorizationContext caller,
        Guid departmentId) =>
        caller.Roles.Any(role =>
            string.Equals(role.RoleCode, RoleCodes.HeadOfDepartment, StringComparison.Ordinal) &&
            role.ScopeDepartmentId == departmentId);

    public static bool IsEventsHead(CurrentEmployeeAuthorizationContext caller) =>
        IsHeadOfDepartment(caller, CalendarKnownIds.EventsDepartmentId);

    public static bool CanCreate(
        CurrentEmployeeAuthorizationContext caller,
        string entryType,
        string? projectScope,
        Guid? departmentId)
    {
        if (IsCeo(caller) || HasActiveAdministrationRole(caller))
        {
            return true;
        }

        return entryType switch
        {
            CalendarEntryTypes.DepartmentMeeting =>
                departmentId is Guid deptId && IsHeadOfDepartment(caller, deptId),

            CalendarEntryTypes.EventDate =>
                IsEventsHead(caller),

            CalendarEntryTypes.Project when projectScope == CalendarProjectScopes.Department =>
                departmentId is Guid projectDeptId &&
                (IsHeadOfDepartment(caller, projectDeptId) || CanManageAnyProject(caller)),

            CalendarEntryTypes.Project when projectScope == CalendarProjectScopes.CompanyWide =>
                CanManageAnyProject(caller),

            CalendarEntryTypes.ClientMeeting =>
                IsActiveAdministrationCommitteeMember(caller),

            CalendarEntryTypes.OnSiteMeeting =>
                false,

            _ => false,
        };
    }

    public static bool CanView(
        CurrentEmployeeAuthorizationContext caller,
        string entryType,
        string? projectScope,
        Guid? departmentId)
    {
        if (IsCeo(caller) || HasActiveAdministrationRole(caller))
        {
            return true;
        }

        return entryType switch
        {
            CalendarEntryTypes.DepartmentMeeting or
            CalendarEntryTypes.EventDate or
            CalendarEntryTypes.OnSiteMeeting =>
                true,

            CalendarEntryTypes.Project when projectScope == CalendarProjectScopes.CompanyWide =>
                true,

            CalendarEntryTypes.Project when projectScope == CalendarProjectScopes.Department =>
                CanManageAnyProject(caller) ||
                (departmentId is Guid deptId && caller.ActiveDepartmentId == deptId),

            CalendarEntryTypes.ClientMeeting =>
                CanViewClientMeetings(caller),

            _ => false,
        };
    }

    /// <summary>
    /// Once created, meetings (DepartmentMeeting, ClientMeeting, OnSiteMeeting) can only be edited or cancelled by
    /// the CEO or company-wide Administration - not even by the department head / committee member who created
    /// them. Projects and Events keep their existing self-management rules.
    /// </summary>
    public static bool CanManage(
        CurrentEmployeeAuthorizationContext caller,
        string entryType,
        string? projectScope,
        Guid? departmentId,
        Guid createdByEmployeeId)
    {
        if (IsCeo(caller) || HasActiveAdministrationRole(caller))
        {
            return true;
        }

        return entryType switch
        {
            CalendarEntryTypes.DepartmentMeeting =>
                false,

            CalendarEntryTypes.EventDate =>
                IsEventsHead(caller),

            CalendarEntryTypes.Project when projectScope == CalendarProjectScopes.Department =>
                departmentId is Guid projectDeptId &&
                (IsHeadOfDepartment(caller, projectDeptId) || CanManageAnyProject(caller)),

            CalendarEntryTypes.Project when projectScope == CalendarProjectScopes.CompanyWide =>
                CanManageAnyProject(caller),

            CalendarEntryTypes.ClientMeeting =>
                false,

            CalendarEntryTypes.OnSiteMeeting =>
                false,

            _ => false,
        };
    }
}
