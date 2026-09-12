using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Calendar.Application;

namespace A.Square.InternalSystem.MeetingDetails.Application;

public static class MeetingDetailsAuthorization
{
    public const string CeoRoleCode = CalendarAuthorization.CeoRoleCode;
    public const string HeadOfDepartmentRoleCode = CalendarAuthorization.HeadOfDepartmentRoleCode;
    public const string AdministrationCommitteeGroupCode = CalendarAuthorization.AdministrationCommitteeGroupCode;

    public const string DepartmentMeeting = "DepartmentMeeting";
    public const string ClientMeeting = "ClientMeeting";
    public const string OnSiteMeeting = "OnSiteMeeting";
    public const string EventDate = "EventDate";
    public const string Project = "Project";

    public static readonly HashSet<string> EligibleEntryTypes = new(StringComparer.Ordinal)
    {
        DepartmentMeeting,
        ClientMeeting,
        OnSiteMeeting,
    };

    public static bool IsEligible(string entryType) =>
        EligibleEntryTypes.Contains(entryType);

    public static bool CanManage(
        CurrentEmployeeAuthorizationContext caller,
        string entryType,
        Guid? departmentId,
        Guid createdByEmployeeId)
    {
        if (CalendarAuthorization.IsCeo(caller))
        {
            return true;
        }

        return entryType switch
        {
            DepartmentMeeting =>
                departmentId is Guid deptId &&
                CalendarAuthorization.IsHeadOfDepartment(caller, deptId),

            ClientMeeting =>
                caller.EmployeeId == createdByEmployeeId &&
                CalendarAuthorization.IsActiveAdministrationCommitteeMember(caller),

            OnSiteMeeting =>
                false,

            _ => false,
        };
    }
}
