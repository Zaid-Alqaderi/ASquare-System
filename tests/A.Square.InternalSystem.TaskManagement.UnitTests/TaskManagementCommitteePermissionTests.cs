using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Domain.Abstractions.Authorization;
using A.Square.InternalSystem.TaskManagement.Application;

namespace A.Square.InternalSystem.TaskManagement.UnitTests;

public sealed class TaskManagementCommitteePermissionTests
{
    [Fact]
    public void View_all_permission_sees_unrelated_tasks_but_cannot_manage_them()
    {
        var caller = Employee(PermissionCodes.Tasks.ViewAll);
        var otherDepartment = Guid.NewGuid();

        Assert.True(TaskManagementAuthorization.CanViewAllTasks(caller));
        Assert.True(TaskManagementAuthorization.CanViewTask(
            caller,
            Guid.NewGuid(),
            [(Guid.NewGuid(), otherDepartment)]));
        Assert.False(TaskManagementAuthorization.CanManageTask(caller, [otherDepartment]));
    }

    [Fact]
    public void Assign_any_permission_allows_creating_and_assigning_anyone()
    {
        var caller = Employee(PermissionCodes.Tasks.AssignAny);

        Assert.True(TaskManagementAuthorization.CanCreateAsManager(caller));
        Assert.True(TaskManagementAuthorization.CanAssignAnyActiveEmployee(caller));
        Assert.False(TaskManagementAuthorization.CanViewAllTasks(caller));
    }

    [Fact]
    public void Plain_employee_cannot_view_unrelated_tasks_or_assign()
    {
        var caller = Employee();

        Assert.False(TaskManagementAuthorization.CanViewTask(
            caller,
            Guid.NewGuid(),
            [(Guid.NewGuid(), Guid.NewGuid())]));
        Assert.False(TaskManagementAuthorization.CanCreateAsManager(caller));
        Assert.False(TaskManagementAuthorization.CanAssignAnyActiveEmployee(caller));
    }

    private static CurrentEmployeeAuthorizationContext Employee(params string[] permissions) =>
        new(Guid.NewGuid(), "Active", Guid.NewGuid(), [new ActiveRoleGrant(RoleCodes.Employee, null)], [])
        {
            Permissions = [.. permissions],
        };
}
