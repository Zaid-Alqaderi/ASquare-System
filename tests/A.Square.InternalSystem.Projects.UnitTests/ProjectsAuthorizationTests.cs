using System.Collections.Immutable;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Projects.Application;
using A.Square.InternalSystem.Projects.Domain;

namespace A.Square.InternalSystem.Projects.UnitTests;

public sealed class ProjectsAuthorizationTests
{
    [Fact]
    public void Member_can_view_but_not_manage()
    {
        var employeeId = Guid.NewGuid();
        var caller = ActiveEmployee(employeeId, roleCode: null);
        var membership = new ProjectMember(Guid.NewGuid(), employeeId, ProjectMemberRoles.Member);

        Assert.True(ProjectsAuthorization.CanView(caller, membership));
        Assert.False(ProjectsAuthorization.CanManage(caller, membership));
    }

    [Fact]
    public void Manager_can_view_and_manage()
    {
        var employeeId = Guid.NewGuid();
        var caller = ActiveEmployee(employeeId, roleCode: null);
        var membership = new ProjectMember(Guid.NewGuid(), employeeId, ProjectMemberRoles.Manager);

        Assert.True(ProjectsAuthorization.CanView(caller, membership));
        Assert.True(ProjectsAuthorization.CanManage(caller, membership));
    }

    [Fact]
    public void Non_member_cannot_view_or_manage()
    {
        var caller = ActiveEmployee(Guid.NewGuid(), roleCode: null);

        Assert.False(ProjectsAuthorization.CanView(caller, membership: null));
        Assert.False(ProjectsAuthorization.CanManage(caller, membership: null));
        Assert.False(ProjectsAuthorization.CanCreate(caller, Guid.NewGuid()));
    }

    [Fact]
    public void Ceo_can_view_and_manage_without_membership()
    {
        var caller = ActiveEmployee(Guid.NewGuid(), roleCode: "CEO");

        Assert.True(ProjectsAuthorization.CanView(caller, membership: null));
        Assert.True(ProjectsAuthorization.CanManage(caller, membership: null));
        Assert.True(ProjectsAuthorization.CanCreate(caller, departmentId: null));
    }

    [Fact]
    public void Global_administration_can_view_and_manage_without_membership()
    {
        var caller = ActiveEmployee(Guid.NewGuid(), roleCode: "Administration");

        Assert.True(ProjectsAuthorization.CanView(caller, membership: null));
        Assert.True(ProjectsAuthorization.CanManage(caller, membership: null));
        Assert.True(ProjectsAuthorization.CanCreate(caller, departmentId: null));
    }

    [Fact]
    public void Department_head_can_create_only_for_their_active_department()
    {
        var departmentId = Guid.NewGuid();
        var caller = new CurrentEmployeeAuthorizationContext(
            Guid.NewGuid(),
            "Active",
            departmentId,
            ImmutableArray.Create(new ActiveRoleGrant("HeadOfDepartment", departmentId)),
            ImmutableArray<ActiveOrganizationalGroup>.Empty);

        Assert.True(ProjectsAuthorization.CanCreate(caller, departmentId));
        Assert.False(ProjectsAuthorization.CanCreate(caller, Guid.NewGuid()));
        Assert.False(ProjectsAuthorization.CanCreate(caller, departmentId: null));
    }

    [Fact]
    public void Department_scoped_administration_grants_no_bypass()
    {
        var caller = new CurrentEmployeeAuthorizationContext(
            Guid.NewGuid(),
            "Active",
            null,
            ImmutableArray.Create(new ActiveRoleGrant("Administration", Guid.NewGuid())),
            ImmutableArray<ActiveOrganizationalGroup>.Empty);

        Assert.False(ProjectsAuthorization.CanView(caller, membership: null));
    }

    [Fact]
    public void Inactive_caller_is_fail_closed()
    {
        var employeeId = Guid.NewGuid();
        var inactive = new CurrentEmployeeAuthorizationContext(
            employeeId,
            "Deactivated",
            null,
            ImmutableArray.Create(new ActiveRoleGrant("CEO", null)),
            ImmutableArray<ActiveOrganizationalGroup>.Empty);
        var membership = new ProjectMember(Guid.NewGuid(), employeeId, ProjectMemberRoles.Manager);

        Assert.False(ProjectsAuthorization.CanView(inactive, membership));
        Assert.False(ProjectsAuthorization.CanManage(inactive, membership));
    }

    private static CurrentEmployeeAuthorizationContext ActiveEmployee(Guid employeeId, string? roleCode) =>
        new(
            employeeId,
            "Active",
            null,
            roleCode is null
                ? ImmutableArray<ActiveRoleGrant>.Empty
                : ImmutableArray.Create(new ActiveRoleGrant(roleCode, null)),
            ImmutableArray<ActiveOrganizationalGroup>.Empty);
}
