using System.Collections.Immutable;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Domain.Abstractions;
using A.Square.InternalSystem.VendorDirectory.Application;

namespace A.Square.InternalSystem.VendorDirectory.UnitTests;

public sealed class VendorDirectoryAuthorizationTests
{
    private static readonly Guid EventsId = WellKnownDepartmentIds.Events;
    private static readonly Guid MarketingId = WellKnownDepartmentIds.Marketing;
    private static readonly Guid ItId = WellKnownDepartmentIds.ItSolutions;

    [Fact]
    public void Ceo_can_view_and_manage_every_department()
    {
        var caller = Context(roles: [new ActiveRoleGrant("CEO", null)]);

        foreach (var departmentId in new[] { EventsId, MarketingId, ItId })
        {
            Assert.True(VendorDirectoryAuthorization.CanView(caller, departmentId));
            Assert.True(VendorDirectoryAuthorization.CanManage(caller, departmentId));
        }

        Assert.Equal(3, VendorDirectoryAuthorization.GetDepartmentCapabilities(caller).Count);
    }

    [Fact]
    public void Department_employee_can_view_own_department_but_not_manage()
    {
        var caller = Context(
            activeDepartmentId: EventsId,
            roles: [new ActiveRoleGrant("Employee", null)]);

        Assert.True(VendorDirectoryAuthorization.CanView(caller, EventsId));
        Assert.False(VendorDirectoryAuthorization.CanManage(caller, EventsId));
        Assert.False(VendorDirectoryAuthorization.CanView(caller, MarketingId));
        Assert.False(VendorDirectoryAuthorization.CanView(caller, ItId));
    }

    [Fact]
    public void Department_head_can_view_and_manage_own_department_without_current_membership()
    {
        var caller = Context(
            activeDepartmentId: null,
            roles: [new ActiveRoleGrant("HeadOfDepartment", EventsId)]);

        Assert.True(VendorDirectoryAuthorization.IsDepartmentHead(caller, EventsId));
        Assert.True(VendorDirectoryAuthorization.CanView(caller, EventsId));
        Assert.True(VendorDirectoryAuthorization.CanManage(caller, EventsId));
    }

    [Fact]
    public void Head_of_one_department_cannot_view_or_manage_another_departments_vendors()
    {
        var caller = Context(
            activeDepartmentId: MarketingId,
            roles: [new ActiveRoleGrant("HeadOfDepartment", MarketingId)]);

        Assert.True(VendorDirectoryAuthorization.CanView(caller, MarketingId));
        Assert.True(VendorDirectoryAuthorization.CanManage(caller, MarketingId));
        Assert.False(VendorDirectoryAuthorization.CanView(caller, EventsId));
        Assert.False(VendorDirectoryAuthorization.CanManage(caller, EventsId));
        Assert.False(VendorDirectoryAuthorization.CanView(caller, ItId));

        var capabilities = VendorDirectoryAuthorization.GetDepartmentCapabilities(caller);
        Assert.Equal([MarketingId], capabilities.Select(c => c.DepartmentId));
    }

    [Fact]
    public void Administration_committee_member_can_view_every_department_but_not_manage()
    {
        var caller = Context(groups:
        [
            new ActiveOrganizationalGroup(Guid.NewGuid(), "ADMINISTRATION_COMMITTEE"),
        ]);

        foreach (var departmentId in new[] { EventsId, MarketingId, ItId })
        {
            Assert.True(VendorDirectoryAuthorization.CanView(caller, departmentId));
            Assert.False(VendorDirectoryAuthorization.CanManage(caller, departmentId));
        }
    }

    [Fact]
    public void Global_administration_can_view_open_and_manage_every_department()
    {
        var caller = Context(roles: [new ActiveRoleGrant("Administration", null)]);

        Assert.False(VendorDirectoryAuthorization.IsAdministrationCommitteeMember(caller));
        foreach (var departmentId in new[] { EventsId, MarketingId, ItId })
        {
            Assert.True(VendorDirectoryAuthorization.CanView(caller, departmentId));
            Assert.True(VendorDirectoryAuthorization.CanOpen(caller, departmentId));
            Assert.True(VendorDirectoryAuthorization.CanManage(caller, departmentId));
        }
    }

    [Theory]
    [InlineData("Inactive")]
    [InlineData("Deactivated")]
    [InlineData("active")]
    public void Non_active_employment_denies_view_and_manage(string status)
    {
        var caller = Context(
            employmentStatus: status,
            activeDepartmentId: EventsId,
            roles: [new ActiveRoleGrant("CEO", null), new ActiveRoleGrant("HeadOfDepartment", EventsId)],
            groups: [new ActiveOrganizationalGroup(Guid.NewGuid(), "ADMINISTRATION_COMMITTEE")]);

        Assert.False(VendorDirectoryAuthorization.CanView(caller, EventsId));
        Assert.False(VendorDirectoryAuthorization.CanManage(caller, EventsId));
    }

    private static CurrentEmployeeAuthorizationContext Context(
        string employmentStatus = "Active",
        Guid? activeDepartmentId = null,
        ImmutableArray<ActiveRoleGrant>? roles = null,
        ImmutableArray<ActiveOrganizationalGroup>? groups = null) =>
        new(
            Guid.NewGuid(),
            employmentStatus,
            activeDepartmentId,
            roles ?? [],
            groups ?? []);
}
