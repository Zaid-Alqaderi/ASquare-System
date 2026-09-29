using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Domain.Abstractions.Authorization;
using A.Square.InternalSystem.FilesRepository.Application;

namespace A.Square.InternalSystem.FilesRepository.UnitTests;

public sealed class FilesRepositoryCommitteePermissionTests
{
    [Fact]
    public void Manage_all_permission_manages_files_of_other_owners()
    {
        var caller = Employee(PermissionCodes.Files.ManageAll);

        Assert.True(FilesRepositoryAuthorization.CanManage(caller, Guid.NewGuid()));
    }

    [Fact]
    public void Without_permission_only_the_owner_manages()
    {
        var caller = Employee();

        Assert.True(FilesRepositoryAuthorization.CanManage(caller, caller.EmployeeId));
        Assert.False(FilesRepositoryAuthorization.CanManage(caller, Guid.NewGuid()));
    }

    private static CurrentEmployeeAuthorizationContext Employee(params string[] permissions) =>
        new(Guid.NewGuid(), "Active", Guid.NewGuid(), [new ActiveRoleGrant(RoleCodes.Employee, null)], [])
        {
            Permissions = [.. permissions],
        };
}
