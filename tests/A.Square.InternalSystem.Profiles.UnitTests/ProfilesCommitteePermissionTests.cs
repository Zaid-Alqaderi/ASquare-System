using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Domain.Abstractions.Authorization;
using A.Square.InternalSystem.Profiles.Application;

namespace A.Square.InternalSystem.Profiles.UnitTests;

public sealed class ProfilesCommitteePermissionTests
{
    [Fact]
    public void Edit_any_permission_allows_editing_another_profile()
    {
        var caller = Employee(PermissionCodes.Profiles.EditAny);

        Assert.True(ProfileAuthorization.CanEditProfile(caller, Guid.NewGuid()));
        Assert.False(ProfileAuthorization.IsCeo(caller));
    }

    [Fact]
    public void Without_permission_only_self_edit_is_allowed()
    {
        var caller = Employee();

        Assert.True(ProfileAuthorization.CanEditProfile(caller, caller.EmployeeId));
        Assert.False(ProfileAuthorization.CanEditProfile(caller, Guid.NewGuid()));
    }

    private static CurrentEmployeeAuthorizationContext Employee(params string[] permissions) =>
        new(Guid.NewGuid(), "Active", Guid.NewGuid(), [new ActiveRoleGrant(RoleCodes.Employee, null)], [])
        {
            Permissions = [.. permissions],
        };
}
