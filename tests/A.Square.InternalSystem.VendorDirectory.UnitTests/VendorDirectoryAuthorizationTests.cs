using System.Collections.Immutable;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Domain.Abstractions;
using A.Square.InternalSystem.VendorDirectory.Application;

namespace A.Square.InternalSystem.VendorDirectory.UnitTests;

public sealed class VendorDirectoryAuthorizationTests
{
    private static readonly Guid EventsId = WellKnownDepartmentIds.Events;
    private static readonly Guid MarketingId = WellKnownDepartmentIds.Marketing;

    [Fact]
    public void Ceo_can_view_and_manage()
    {
        var caller = Context(roles: [new ActiveRoleGrant("CEO", null)]);

        Assert.True(VendorDirectoryAuthorization.CanView(caller));
        Assert.True(VendorDirectoryAuthorization.CanManage(caller));
    }

    [Fact]
    public void Events_employee_can_view_but_not_manage()
    {
        var caller = Context(
            activeDepartmentId: EventsId,
            roles: [new ActiveRoleGrant("Employee", null)]);

        Assert.True(VendorDirectoryAuthorization.CanView(caller));
        Assert.False(VendorDirectoryAuthorization.CanManage(caller));
    }

    [Fact]
    public void Events_head_can_view_and_manage_without_current_Events_membership()
    {
        var caller = Context(
            activeDepartmentId: null,
            roles: [new ActiveRoleGrant("HeadOfDepartment", EventsId)]);

        Assert.True(VendorDirectoryAuthorization.IsEventsHead(caller));
        Assert.True(VendorDirectoryAuthorization.CanView(caller));
        Assert.True(VendorDirectoryAuthorization.CanManage(caller));
    }

    [Fact]
    public void Non_Events_head_cannot_view_or_manage_without_committee_membership()
    {
        var caller = Context(
            activeDepartmentId: MarketingId,
            roles: [new ActiveRoleGrant("HeadOfDepartment", MarketingId)]);

        Assert.False(VendorDirectoryAuthorization.CanView(caller));
        Assert.False(VendorDirectoryAuthorization.CanManage(caller));
    }

    [Fact]
    public void Administration_committee_member_can_view_but_not_manage()
    {
        var caller = Context(groups:
        [
            new ActiveOrganizationalGroup(Guid.NewGuid(), "ADMINISTRATION_COMMITTEE"),
        ]);

        Assert.True(VendorDirectoryAuthorization.CanView(caller));
        Assert.False(VendorDirectoryAuthorization.CanManage(caller));
    }

    [Fact]
    public void Global_administration_can_view_open_and_manage()
    {
        var caller = Context(roles: [new ActiveRoleGrant("Administration", null)]);

        Assert.False(VendorDirectoryAuthorization.IsAdministrationCommitteeMember(caller));
        Assert.True(VendorDirectoryAuthorization.CanView(caller));
        Assert.True(VendorDirectoryAuthorization.CanOpen(caller));
        Assert.True(VendorDirectoryAuthorization.CanManage(caller));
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

        Assert.False(VendorDirectoryAuthorization.CanView(caller));
        Assert.False(VendorDirectoryAuthorization.CanManage(caller));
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
