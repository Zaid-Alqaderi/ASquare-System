using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Calendar.Domain;

namespace A.Square.InternalSystem.Calendar.Application;

public static class CalendarAuthorization
{
    public const string CeoRoleCode = "CEO";
    public const string HeadOfDepartmentRoleCode = "HeadOfDepartment";
    public const string AdministrationRoleCode = "Administration";
    public const string AdministrationCommitteeGroupCode = "ADMINISTRATION_COMMITTEE";

    public static bool IsCeo(CurrentEmployeeAuthorizationContext caller) =>
        caller.Roles.Any(role =>
            string.Equals(role.RoleCode, CeoRoleCode, StringComparison.Ordinal));

    public static bool HasActiveAdministrationRole(CurrentEmployeeAuthorizationContext caller) =>
        caller.Roles.Any(role =>
            string.Equals(role.RoleCode, AdministrationRoleCode, StringComparison.Ordinal));

    public static bool IsActiveAdministrationCommitteeMember(CurrentEmployeeAuthorizationContext caller) =>
        caller.OrganizationalGroups.Any(group =>
            string.Equals(group.GroupCode, AdministrationCommitteeGroupCode, StringComparison.Ordinal));

    public static bool IsHeadOfDepartment(
        CurrentEmployeeAuthorizationContext caller,
        Guid departmentId) =>
        caller.Roles.Any(role =>
            string.Equals(role.RoleCode, HeadOfDepartmentRoleCode, StringComparison.Ordinal) &&
            role.ScopeDepartmentId == departmentId);

    public static bool IsEventsHead(CurrentEmployeeAuthorizationContext caller) =>
        IsHeadOfDepartment(caller, CalendarKnownIds.EventsDepartmentId);

    public static bool CanCreate(
        CurrentEmployeeAuthorizationContext caller,
        string entryType,
        string? projectScope,
        Guid? departmentId)
    {
        if (IsCeo(caller))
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
                (IsHeadOfDepartment(caller, projectDeptId) || HasActiveAdministrationRole(caller)),

            CalendarEntryTypes.Project when projectScope == CalendarProjectScopes.CompanyWide =>
                HasActiveAdministrationRole(caller),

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
        if (IsCeo(caller))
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
                HasActiveAdministrationRole(caller) ||
                (departmentId is Guid deptId && caller.ActiveDepartmentId == deptId),

            CalendarEntryTypes.ClientMeeting =>
                IsActiveAdministrationCommitteeMember(caller),

            _ => false,
        };
    }

    public static bool CanManage(
        CurrentEmployeeAuthorizationContext caller,
        string entryType,
        string? projectScope,
        Guid? departmentId,
        Guid createdByEmployeeId)
    {
        if (IsCeo(caller))
        {
            return true;
        }

        return entryType switch
        {
            CalendarEntryTypes.DepartmentMeeting =>
                departmentId is Guid deptId &&
                caller.EmployeeId == createdByEmployeeId &&
                IsHeadOfDepartment(caller, deptId),

            CalendarEntryTypes.EventDate =>
                IsEventsHead(caller),

            CalendarEntryTypes.Project when projectScope == CalendarProjectScopes.Department =>
                departmentId is Guid projectDeptId &&
                (IsHeadOfDepartment(caller, projectDeptId) || HasActiveAdministrationRole(caller)),

            CalendarEntryTypes.Project when projectScope == CalendarProjectScopes.CompanyWide =>
                HasActiveAdministrationRole(caller),

            CalendarEntryTypes.ClientMeeting =>
                caller.EmployeeId == createdByEmployeeId &&
                IsActiveAdministrationCommitteeMember(caller),

            CalendarEntryTypes.OnSiteMeeting =>
                false,

            _ => false,
        };
    }
}
