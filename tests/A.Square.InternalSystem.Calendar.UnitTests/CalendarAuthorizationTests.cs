using System.Collections.Immutable;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Calendar.Application;
using A.Square.InternalSystem.Calendar.Domain;
using A.Square.InternalSystem.Domain.Abstractions;

namespace A.Square.InternalSystem.Calendar.UnitTests;

public sealed class CalendarAuthorizationTests
{
    private static readonly Guid MarketingId = WellKnownDepartmentIds.Marketing;
    private static readonly Guid ItSolutionsId = WellKnownDepartmentIds.ItSolutions;
    private static readonly Guid EventsId = CalendarKnownIds.EventsDepartmentId;
    private static readonly Guid CreatorId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid OtherId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

    [Fact]
    public void Ceo_can_create_view_and_manage_all_entry_types()
    {
        var ceo = Context(CreatorId, roles: [new ActiveRoleGrant("CEO", null)]);

        Assert.True(CalendarAuthorization.CanCreate(ceo, CalendarEntryTypes.DepartmentMeeting, null, MarketingId));
        Assert.True(CalendarAuthorization.CanCreate(ceo, CalendarEntryTypes.EventDate, null, EventsId));
        Assert.True(CalendarAuthorization.CanCreate(
            ceo, CalendarEntryTypes.Project, CalendarProjectScopes.Department, MarketingId));
        Assert.True(CalendarAuthorization.CanCreate(
            ceo, CalendarEntryTypes.Project, CalendarProjectScopes.CompanyWide, null));
        Assert.True(CalendarAuthorization.CanCreate(ceo, CalendarEntryTypes.ClientMeeting, null, null));
        Assert.True(CalendarAuthorization.CanCreate(ceo, CalendarEntryTypes.OnSiteMeeting, null, null));

        Assert.True(CalendarAuthorization.CanView(ceo, CalendarEntryTypes.ClientMeeting, null, null));
        Assert.True(CalendarAuthorization.CanView(
            ceo, CalendarEntryTypes.Project, CalendarProjectScopes.Department, ItSolutionsId));

        Assert.True(CalendarAuthorization.CanManage(
            ceo, CalendarEntryTypes.OnSiteMeeting, null, null, OtherId));
        Assert.True(CalendarAuthorization.CanManage(
            ceo, CalendarEntryTypes.ClientMeeting, null, null, OtherId));
    }

    [Fact]
    public void HeadOfDepartment_create_view_manage_edges_for_department_meeting_and_projects()
    {
        var head = Context(
            CreatorId,
            activeDepartmentId: MarketingId,
            roles: [new ActiveRoleGrant("HeadOfDepartment", MarketingId)]);

        Assert.True(CalendarAuthorization.CanCreate(
            head, CalendarEntryTypes.DepartmentMeeting, null, MarketingId));
        Assert.False(CalendarAuthorization.CanCreate(
            head, CalendarEntryTypes.DepartmentMeeting, null, ItSolutionsId));
        Assert.False(CalendarAuthorization.CanCreate(head, CalendarEntryTypes.EventDate, null, EventsId));
        Assert.False(CalendarAuthorization.CanCreate(head, CalendarEntryTypes.ClientMeeting, null, null));
        Assert.False(CalendarAuthorization.CanCreate(head, CalendarEntryTypes.OnSiteMeeting, null, null));

        Assert.True(CalendarAuthorization.CanCreate(
            head, CalendarEntryTypes.Project, CalendarProjectScopes.Department, MarketingId));
        Assert.False(CalendarAuthorization.CanCreate(
            head, CalendarEntryTypes.Project, CalendarProjectScopes.Department, ItSolutionsId));
        Assert.False(CalendarAuthorization.CanCreate(
            head, CalendarEntryTypes.Project, CalendarProjectScopes.CompanyWide, null));

        Assert.True(CalendarAuthorization.CanView(
            head, CalendarEntryTypes.Project, CalendarProjectScopes.Department, MarketingId));
        Assert.False(CalendarAuthorization.CanView(
            head, CalendarEntryTypes.Project, CalendarProjectScopes.Department, ItSolutionsId));
        Assert.True(CalendarAuthorization.CanView(
            head, CalendarEntryTypes.Project, CalendarProjectScopes.CompanyWide, null));
        Assert.False(CalendarAuthorization.CanView(head, CalendarEntryTypes.ClientMeeting, null, null));

        Assert.True(CalendarAuthorization.CanManage(
            head, CalendarEntryTypes.DepartmentMeeting, null, MarketingId, CreatorId));
        Assert.False(CalendarAuthorization.CanManage(
            head, CalendarEntryTypes.DepartmentMeeting, null, MarketingId, OtherId));
        Assert.True(CalendarAuthorization.CanManage(
            head, CalendarEntryTypes.Project, CalendarProjectScopes.Department, MarketingId, OtherId));
        Assert.False(CalendarAuthorization.CanManage(
            head, CalendarEntryTypes.Project, CalendarProjectScopes.CompanyWide, null, CreatorId));
    }

    [Fact]
    public void Events_head_can_create_and_manage_EventDate_only_via_Events_scope()
    {
        var eventsHead = Context(
            CreatorId,
            activeDepartmentId: EventsId,
            roles: [new ActiveRoleGrant("HeadOfDepartment", EventsId)]);

        Assert.True(CalendarAuthorization.IsEventsHead(eventsHead));
        Assert.True(CalendarAuthorization.CanCreate(eventsHead, CalendarEntryTypes.EventDate, null, EventsId));
        Assert.True(CalendarAuthorization.CanManage(
            eventsHead, CalendarEntryTypes.EventDate, null, EventsId, OtherId));

        var otherHead = Context(
            CreatorId,
            activeDepartmentId: MarketingId,
            roles: [new ActiveRoleGrant("HeadOfDepartment", MarketingId)]);
        Assert.False(CalendarAuthorization.IsEventsHead(otherHead));
        Assert.False(CalendarAuthorization.CanCreate(otherHead, CalendarEntryTypes.EventDate, null, EventsId));
    }

    [Fact]
    public void Administration_role_can_create_view_and_manage_every_calendar_type()
    {
        var adminRole = Context(
            CreatorId,
            roles: [new ActiveRoleGrant("Administration", null)]);

        Assert.True(CalendarAuthorization.HasActiveAdministrationRole(adminRole));
        Assert.False(CalendarAuthorization.IsActiveAdministrationCommitteeMember(adminRole));

        Assert.True(CalendarAuthorization.CanCreate(
            adminRole, CalendarEntryTypes.Project, CalendarProjectScopes.Department, MarketingId));
        Assert.True(CalendarAuthorization.CanCreate(
            adminRole, CalendarEntryTypes.Project, CalendarProjectScopes.CompanyWide, null));
        Assert.True(CalendarAuthorization.CanCreate(adminRole, CalendarEntryTypes.DepartmentMeeting, null, MarketingId));
        Assert.True(CalendarAuthorization.CanCreate(adminRole, CalendarEntryTypes.EventDate, null, EventsId));
        Assert.True(CalendarAuthorization.CanCreate(adminRole, CalendarEntryTypes.ClientMeeting, null, null));
        Assert.True(CalendarAuthorization.CanCreate(adminRole, CalendarEntryTypes.OnSiteMeeting, null, null));

        Assert.True(CalendarAuthorization.CanView(
            adminRole, CalendarEntryTypes.Project, CalendarProjectScopes.Department, ItSolutionsId));
        Assert.True(CalendarAuthorization.CanView(adminRole, CalendarEntryTypes.ClientMeeting, null, null));

        Assert.True(CalendarAuthorization.CanManage(
            adminRole, CalendarEntryTypes.Project, CalendarProjectScopes.CompanyWide, null, OtherId));
        Assert.True(CalendarAuthorization.CanManage(
            adminRole, CalendarEntryTypes.DepartmentMeeting, null, MarketingId, OtherId));
        Assert.True(CalendarAuthorization.CanManage(
            adminRole, CalendarEntryTypes.ClientMeeting, null, null, OtherId));
        Assert.True(CalendarAuthorization.CanManage(
            adminRole, CalendarEntryTypes.OnSiteMeeting, null, null, OtherId));
    }

    [Fact]
    public void Administration_committee_can_create_view_and_creator_only_manage_ClientMeeting()
    {
        var committee = Context(
            CreatorId,
            groups: [new ActiveOrganizationalGroup(
                Guid.Parse("30000000-0000-0000-0000-000000000001"),
                CalendarAuthorization.AdministrationCommitteeGroupCode)]);

        Assert.True(CalendarAuthorization.IsActiveAdministrationCommitteeMember(committee));
        Assert.False(CalendarAuthorization.HasActiveAdministrationRole(committee));

        Assert.True(CalendarAuthorization.CanCreate(committee, CalendarEntryTypes.ClientMeeting, null, null));
        Assert.True(CalendarAuthorization.CanView(committee, CalendarEntryTypes.ClientMeeting, null, null));
        Assert.True(CalendarAuthorization.CanManage(
            committee, CalendarEntryTypes.ClientMeeting, null, null, CreatorId));
        Assert.False(CalendarAuthorization.CanManage(
            committee, CalendarEntryTypes.ClientMeeting, null, null, OtherId));

        Assert.False(CalendarAuthorization.CanCreate(
            committee, CalendarEntryTypes.Project, CalendarProjectScopes.CompanyWide, null));
        Assert.False(CalendarAuthorization.CanCreate(committee, CalendarEntryTypes.OnSiteMeeting, null, null));
    }

    [Fact]
    public void Ordinary_employee_cannot_create_ClientMeeting_A_or_manage_OnSite()
    {
        var employee = Context(
            CreatorId,
            activeDepartmentId: MarketingId,
            roles: [new ActiveRoleGrant("Employee", null)]);

        Assert.False(CalendarAuthorization.CanCreate(employee, CalendarEntryTypes.ClientMeeting, null, null));
        Assert.False(CalendarAuthorization.CanView(employee, CalendarEntryTypes.ClientMeeting, null, null));
        Assert.False(CalendarAuthorization.CanCreate(employee, CalendarEntryTypes.OnSiteMeeting, null, null));
        Assert.False(CalendarAuthorization.CanManage(
            employee, CalendarEntryTypes.OnSiteMeeting, null, null, CreatorId));

        Assert.True(CalendarAuthorization.CanView(employee, CalendarEntryTypes.DepartmentMeeting, null, MarketingId));
        Assert.True(CalendarAuthorization.CanView(employee, CalendarEntryTypes.OnSiteMeeting, null, null));
        Assert.True(CalendarAuthorization.CanView(
            employee, CalendarEntryTypes.Project, CalendarProjectScopes.Department, MarketingId));
        Assert.False(CalendarAuthorization.CanView(
            employee, CalendarEntryTypes.Project, CalendarProjectScopes.Department, ItSolutionsId));
    }

    [Fact]
    public void Role_and_group_codes_are_ordinal_exact()
    {
        Assert.False(CalendarAuthorization.IsCeo(Context(roles: [new ActiveRoleGrant("ceo", null)])));
        Assert.False(CalendarAuthorization.HasActiveAdministrationRole(
            Context(roles: [new ActiveRoleGrant("administration", null)])));
        Assert.False(CalendarAuthorization.IsActiveAdministrationCommitteeMember(
            Context(groups: [new ActiveOrganizationalGroup(Guid.NewGuid(), "administration_committee")])));
    }

    private static CurrentEmployeeAuthorizationContext Context(
        Guid? employeeId = null,
        Guid? activeDepartmentId = null,
        ImmutableArray<ActiveRoleGrant>? roles = null,
        ImmutableArray<ActiveOrganizationalGroup>? groups = null) =>
        new(
            employeeId ?? Guid.NewGuid(),
            EmploymentStatus: "Active",
            ActiveDepartmentId: activeDepartmentId,
            Roles: roles ?? [],
            OrganizationalGroups: groups ?? []);
}
