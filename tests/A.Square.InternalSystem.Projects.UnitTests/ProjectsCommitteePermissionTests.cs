using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Domain.Abstractions.Authorization;
using A.Square.InternalSystem.Projects.Application;

namespace A.Square.InternalSystem.Projects.UnitTests;

public sealed class ProjectsCommitteePermissionTests
{
    [Fact]
    public void View_all_permission_views_non_member_projects_but_cannot_manage()
    {
        var caller = Employee(PermissionCodes.Projects.ViewAll);

        Assert.True(ProjectsAuthorization.CanViewAll(caller));
        Assert.True(ProjectsAuthorization.CanView(caller, membership: null));
        Assert.False(ProjectsAuthorization.CanManage(caller, membership: null));
    }

    [Fact]
    public void Manage_all_permission_views_and_manages_non_member_projects()
    {
        var caller = Employee(PermissionCodes.Projects.ManageAll);

        Assert.True(ProjectsAuthorization.CanViewAll(caller));
        Assert.True(ProjectsAuthorization.CanManage(caller, membership: null));
    }

    [Fact]
    public void Non_member_without_permission_cannot_view()
    {
        var caller = Employee();

        Assert.False(ProjectsAuthorization.CanViewAll(caller));
        Assert.False(ProjectsAuthorization.CanView(caller, membership: null));
    }

    private static CurrentEmployeeAuthorizationContext Employee(params string[] permissions) =>
        new(Guid.NewGuid(), "Active", Guid.NewGuid(), [new ActiveRoleGrant(RoleCodes.Employee, null)], [])
        {
            Permissions = [.. permissions],
        };
}
