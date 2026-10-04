using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Calendar.Application;
using A.Square.InternalSystem.Calendar.Domain;
using A.Square.InternalSystem.Domain.Abstractions.Authorization;

namespace A.Square.InternalSystem.Calendar.UnitTests;

public sealed class CalendarCommitteePermissionTests
{
    private static readonly Guid MarketingId = Guid.Parse("10000000-0000-0000-0000-000000000002");
    private static readonly Guid ItId = Guid.Parse("10000000-0000-0000-0000-000000000001");

    [Fact]
    public void Client_meetings_view_permission_grants_view_but_not_create_or_manage()
    {
        var caller = Employee(ItId, PermissionCodes.Calendar.ClientMeetingsView);

        Assert.True(CalendarAuthorization.CanView(caller, CalendarEntryTypes.ClientMeeting, null, null));
        Assert.False(CalendarAuthorization.CanCreate(caller, CalendarEntryTypes.ClientMeeting, null, null));
        Assert.False(CalendarAuthorization.CanManage(
            caller,
            CalendarEntryTypes.ClientMeeting,
            null,
            null,
            caller.EmployeeId));
    }

    [Fact]
    public void Client_meetings_stay_hidden_without_permission_or_committee_membership()
    {
        var caller = Employee(ItId, PermissionCodes.Calendar.ProjectsManage);

        Assert.False(CalendarAuthorization.CanView(caller, CalendarEntryTypes.ClientMeeting, null, null));
        Assert.False(CalendarAuthorization.CanViewClientMeetings(caller));
    }

    [Fact]
    public void Projects_manage_permission_covers_both_project_scopes()
    {
        var caller = Employee(ItId, PermissionCodes.Calendar.ProjectsManage);

        Assert.True(CalendarAuthorization.CanCreate(
            caller,
            CalendarEntryTypes.Project,
            CalendarProjectScopes.CompanyWide,
            null));
        Assert.True(CalendarAuthorization.CanCreate(
            caller,
            CalendarEntryTypes.Project,
            CalendarProjectScopes.Department,
            MarketingId));
        Assert.True(CalendarAuthorization.CanView(
            caller,
            CalendarEntryTypes.Project,
            CalendarProjectScopes.Department,
            MarketingId));
        Assert.True(CalendarAuthorization.CanManage(
            caller,
            CalendarEntryTypes.Project,
            CalendarProjectScopes.Department,
            MarketingId,
            Guid.NewGuid()));
    }

    [Fact]
    public void Without_projects_manage_permission_other_department_projects_stay_hidden()
    {
        var caller = Employee(ItId);

        Assert.False(CalendarAuthorization.CanView(
            caller,
            CalendarEntryTypes.Project,
            CalendarProjectScopes.Department,
            MarketingId));
        Assert.False(CalendarAuthorization.CanCreate(
            caller,
            CalendarEntryTypes.Project,
            CalendarProjectScopes.CompanyWide,
            null));
    }

    [Fact]
    public void Permissions_of_a_deactivated_employee_grant_nothing()
    {
        var caller = new CurrentEmployeeAuthorizationContext(
            Guid.NewGuid(),
            "Deactivated",
            ItId,
            [new ActiveRoleGrant(RoleCodes.Employee, null)],
            [])
        {
            Permissions = [PermissionCodes.Calendar.ClientMeetingsView],
        };

        Assert.False(CalendarAuthorization.CanViewClientMeetings(caller));
    }

    private static CurrentEmployeeAuthorizationContext Employee(Guid departmentId, params string[] permissions) =>
        new(Guid.NewGuid(), "Active", departmentId, [new ActiveRoleGrant(RoleCodes.Employee, null)], [])
        {
            Permissions = [.. permissions],
        };
}
