using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Calendar.Application;
using A.Square.InternalSystem.Domain.Abstractions.Authorization;

namespace A.Square.InternalSystem.MeetingDetails.Application;

public static class MeetingDetailsAuthorization
{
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

    /// <summary>
    /// Meeting details belong to the meeting's participants: anyone CEO, company-wide Administration, or an
    /// active internal participant of the meeting can add to them, regardless of who created the meeting or
    /// manages it. This is deliberately broader than <see cref="CalendarAuthorization.CanManage"/>, which governs
    /// editing/cancelling the meeting itself.
    /// </summary>
    public static bool CanManage(
        CurrentEmployeeAuthorizationContext caller,
        string entryType,
        bool callerIsParticipant)
    {
        if (CalendarAuthorization.IsCeo(caller) ||
            CalendarAuthorization.HasActiveAdministrationRole(caller))
        {
            return true;
        }

        return IsEligible(entryType) && callerIsParticipant;
    }
}
