using System.Collections.Immutable;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.EmploymentPortal.Application;
using A.Square.InternalSystem.EmploymentPortal.Domain;

namespace A.Square.InternalSystem.EmploymentPortal.UnitTests;

public sealed class EmploymentPortalAuthorizationTests
{
    [Fact]
    public void Active_ceo_is_authorized()
    {
        var caller = Context(
            status: "Active",
            roles: [new ActiveRoleGrant(EmploymentPortalRoleCodes.ChiefExecutiveOfficer, null)]);

        Assert.True(EmploymentPortalAuthorization.IsActiveCeo(caller));
    }

    [Theory]
    [InlineData("PendingOnboarding")]
    [InlineData("Deactivated")]
    [InlineData("active")]
    public void Non_active_status_is_not_authorized(string status)
    {
        var caller = Context(
            status: status,
            roles: [new ActiveRoleGrant(EmploymentPortalRoleCodes.ChiefExecutiveOfficer, null)]);

        Assert.False(EmploymentPortalAuthorization.IsActiveCeo(caller));
    }

    [Fact]
    public void Administration_head_employee_and_committee_are_not_authorized()
    {
        Assert.False(EmploymentPortalAuthorization.IsActiveCeo(Context(
            roles: [new ActiveRoleGrant(EmploymentPortalRoleCodes.Administration, null)])));
        Assert.False(EmploymentPortalAuthorization.IsActiveCeo(Context(
            roles: [new ActiveRoleGrant(EmploymentPortalRoleCodes.HeadOfDepartment, Guid.NewGuid())])));
        Assert.False(EmploymentPortalAuthorization.IsActiveCeo(Context(
            roles: [new ActiveRoleGrant(EmploymentPortalRoleCodes.Employee, null)])));
        Assert.False(EmploymentPortalAuthorization.IsActiveCeo(Context(
            groups: [new ActiveOrganizationalGroup(Guid.NewGuid(), "ADMINISTRATION_COMMITTEE")])));
    }

    [Fact]
    public void Scoped_ceo_role_is_not_authorized()
    {
        var caller = Context(
            roles: [new ActiveRoleGrant(EmploymentPortalRoleCodes.ChiefExecutiveOfficer, Guid.NewGuid())]);

        Assert.False(EmploymentPortalAuthorization.IsActiveCeo(caller));
    }

    private static CurrentEmployeeAuthorizationContext Context(
        string status = "Active",
        Guid? departmentId = null,
        IEnumerable<ActiveRoleGrant>? roles = null,
        IEnumerable<ActiveOrganizationalGroup>? groups = null) =>
        new(
            Guid.NewGuid(),
            status,
            departmentId,
            (roles ?? []).ToImmutableArray(),
            (groups ?? []).ToImmutableArray());
}
