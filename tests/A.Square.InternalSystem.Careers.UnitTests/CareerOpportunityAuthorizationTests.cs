using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Careers.Application;
using A.Square.InternalSystem.Domain.Abstractions;
using A.Square.InternalSystem.Domain.Abstractions.Authorization;

namespace A.Square.InternalSystem.Careers.UnitTests;

public sealed class CareerOpportunityAuthorizationTests
{
    [Fact]
    public void Ceo_manages_every_department()
    {
        var caller = Active(
            WellKnownDepartmentIds.Marketing,
            [new ActiveRoleGrant(RoleCodes.CEO, null)]);

        Assert.True(CareerOpportunityAuthorization.CanManageAllDepartments(caller));
        Assert.True(CareerOpportunityAuthorization.CanManageDepartment(caller, WellKnownDepartmentIds.Events));
    }

    [Fact]
    public void Global_administration_manages_every_department()
    {
        var caller = Active(
            WellKnownDepartmentIds.Marketing,
            [new ActiveRoleGrant(RoleCodes.Administration, null)]);

        Assert.True(CareerOpportunityAuthorization.CanManageAllDepartments(caller));
        Assert.True(CareerOpportunityAuthorization.CanManageDepartment(caller, WellKnownDepartmentIds.Events));
    }

    [Fact]
    public void Head_manages_only_the_matching_active_department()
    {
        var caller = Active(
            WellKnownDepartmentIds.Marketing,
            [new ActiveRoleGrant(RoleCodes.HeadOfDepartment, WellKnownDepartmentIds.Marketing)]);

        Assert.True(CareerOpportunityAuthorization.CanManageDepartment(caller, WellKnownDepartmentIds.Marketing));
        Assert.False(CareerOpportunityAuthorization.CanManageDepartment(caller, WellKnownDepartmentIds.Events));
        Assert.False(CareerOpportunityAuthorization.CanManageAllDepartments(caller));
    }

    [Fact]
    public void Committee_permission_adds_all_department_authority()
    {
        var caller = Active(
            WellKnownDepartmentIds.Marketing,
            [new ActiveRoleGrant(RoleCodes.Employee, null)],
            PermissionCodes.Careers.ManageAll);

        Assert.True(CareerOpportunityAuthorization.CanManageAllDepartments(caller));
        Assert.True(CareerOpportunityAuthorization.CanManageDepartment(caller, WellKnownDepartmentIds.ItSolutions));
    }

    [Fact]
    public void Committee_membership_without_permission_adds_no_authority()
    {
        var caller = new CurrentEmployeeAuthorizationContext(
            Guid.NewGuid(),
            "Active",
            WellKnownDepartmentIds.Marketing,
            [new ActiveRoleGrant(RoleCodes.Employee, null)],
            [new ActiveOrganizationalGroup(Guid.NewGuid(), OrganizationalGroupCodes.AdministrationCommittee)]);

        Assert.False(CareerOpportunityAuthorization.CanManageDepartment(caller, WellKnownDepartmentIds.Marketing));
    }

    [Fact]
    public void Inactive_employee_cannot_use_a_permission()
    {
        var caller = Active(
            WellKnownDepartmentIds.Marketing,
            [new ActiveRoleGrant(RoleCodes.Employee, null)],
            PermissionCodes.Careers.ManageAll) with
        {
            EmploymentStatus = "Deactivated",
        };

        Assert.False(CareerOpportunityAuthorization.CanManageAllDepartments(caller));
        Assert.False(CareerOpportunityAuthorization.CanManageDepartment(caller, WellKnownDepartmentIds.Marketing));
    }

    private static CurrentEmployeeAuthorizationContext Active(
        Guid departmentId,
        IReadOnlyCollection<ActiveRoleGrant> roles,
        params string[] permissions) =>
        new(
            Guid.NewGuid(),
            "Active",
            departmentId,
            [.. roles],
            [])
        {
            Permissions = [.. permissions],
        };
}
