using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Domain.Abstractions;
using A.Square.InternalSystem.Domain.Abstractions.Authorization;
using A.Square.InternalSystem.VendorDirectory.Application;

namespace A.Square.InternalSystem.VendorDirectory.UnitTests;

public sealed class VendorDirectoryCommitteePermissionTests
{
    private static readonly Guid DepartmentId = WellKnownDepartmentIds.Marketing;
    private static readonly Guid OtherDepartmentId = WellKnownDepartmentIds.Events;

    [Fact]
    public void View_permission_lists_every_department_but_does_not_open_or_manage()
    {
        var caller = Employee(PermissionCodes.Vendors.View);

        Assert.True(VendorDirectoryAuthorization.CanView(caller, DepartmentId));
        Assert.True(VendorDirectoryAuthorization.CanView(caller, OtherDepartmentId));
        Assert.False(VendorDirectoryAuthorization.CanOpen(caller, DepartmentId));
        Assert.False(VendorDirectoryAuthorization.CanManage(caller, DepartmentId));
    }

    [Fact]
    public void Open_permission_lists_and_opens_but_does_not_manage()
    {
        var caller = Employee(PermissionCodes.Vendors.Open);

        Assert.True(VendorDirectoryAuthorization.CanView(caller, DepartmentId));
        Assert.True(VendorDirectoryAuthorization.CanOpen(caller, DepartmentId));
        Assert.False(VendorDirectoryAuthorization.CanManage(caller, DepartmentId));
    }

    [Fact]
    public void Edit_permission_implies_view_open_and_manage()
    {
        var caller = Employee(PermissionCodes.Vendors.Edit);

        Assert.True(VendorDirectoryAuthorization.CanView(caller, DepartmentId));
        Assert.True(VendorDirectoryAuthorization.CanOpen(caller, DepartmentId));
        Assert.True(VendorDirectoryAuthorization.CanManage(caller, DepartmentId));
    }

    [Fact]
    public void Non_department_employee_without_permissions_gets_nothing()
    {
        var caller = Employee();

        Assert.False(VendorDirectoryAuthorization.CanView(caller, OtherDepartmentId));
        Assert.False(VendorDirectoryAuthorization.CanOpen(caller, OtherDepartmentId));
        Assert.False(VendorDirectoryAuthorization.CanManage(caller, OtherDepartmentId));
    }

    [Fact]
    public void Deactivated_employee_permissions_are_ignored()
    {
        var caller = new CurrentEmployeeAuthorizationContext(
            Guid.NewGuid(),
            "Deactivated",
            WellKnownDepartmentIds.Marketing,
            [],
            [])
        {
            Permissions = [PermissionCodes.Vendors.Edit],
        };

        Assert.False(VendorDirectoryAuthorization.CanView(caller, DepartmentId));
        Assert.False(VendorDirectoryAuthorization.CanManage(caller, DepartmentId));
    }

    private static CurrentEmployeeAuthorizationContext Employee(params string[] permissions) =>
        new(
            Guid.NewGuid(),
            "Active",
            WellKnownDepartmentIds.Marketing,
            [new ActiveRoleGrant(RoleCodes.Employee, null)],
            [])
        {
            Permissions = [.. permissions],
        };
}
