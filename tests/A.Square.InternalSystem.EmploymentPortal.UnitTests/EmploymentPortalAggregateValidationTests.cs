using A.Square.InternalSystem.EmploymentPortal.Application;
using A.Square.InternalSystem.EmploymentPortal.Domain;
using A.Square.InternalSystem.Organization.Domain;

namespace A.Square.InternalSystem.EmploymentPortal.UnitTests;

public sealed class EmploymentPortalAggregateValidationTests
{
    [Fact]
    public void Head_of_department_requires_matching_department_scope()
    {
        Assert.False(EmploymentPortalAggregateValidation.TryValidateRolePlan(
            [new EmploymentPortalRoleAssignmentInput(EmploymentPortalRoleCodes.HeadOfDepartment, Guid.NewGuid())],
            FoundationReferenceData.Departments.MarketingId,
            allowCeoRole: false,
            out _,
            out var error));
        Assert.Contains("scope", error, StringComparison.OrdinalIgnoreCase);

        Assert.True(EmploymentPortalAggregateValidation.TryValidateRolePlan(
            [new EmploymentPortalRoleAssignmentInput(
                EmploymentPortalRoleCodes.HeadOfDepartment,
                FoundationReferenceData.Departments.MarketingId)],
            FoundationReferenceData.Departments.MarketingId,
            allowCeoRole: false,
            out var normalized,
            out _));
        Assert.Equal(
            FoundationReferenceData.Departments.MarketingId,
            Assert.Single(normalized).ScopeDepartmentId);
    }

    [Fact]
    public void Ceo_role_is_rejected_outside_handover_plan()
    {
        Assert.False(EmploymentPortalAggregateValidation.TryValidateRolePlan(
            [new EmploymentPortalRoleAssignmentInput(EmploymentPortalRoleCodes.ChiefExecutiveOfficer, null)],
            departmentId: null,
            allowCeoRole: false,
            out _,
            out var error));
        Assert.Contains("handover", error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Administration_forbids_active_department()
    {
        Assert.False(EmploymentPortalAggregateValidation.TryValidateRolePlan(
            [new EmploymentPortalRoleAssignmentInput(EmploymentPortalRoleCodes.Administration, null)],
            FoundationReferenceData.Departments.EventsId,
            allowCeoRole: false,
            out _,
            out var error));
        Assert.Contains("department", error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Employee_requires_department_and_forbids_scope()
    {
        Assert.False(EmploymentPortalAggregateValidation.TryValidateRolePlan(
            [new EmploymentPortalRoleAssignmentInput(EmploymentPortalRoleCodes.Employee, null)],
            departmentId: null,
            allowCeoRole: false,
            out _,
            out _));

        Assert.False(EmploymentPortalAggregateValidation.TryValidateRolePlan(
            [new EmploymentPortalRoleAssignmentInput(
                EmploymentPortalRoleCodes.Employee,
                FoundationReferenceData.Departments.MarketingId)],
            FoundationReferenceData.Departments.MarketingId,
            allowCeoRole: false,
            out _,
            out var scopedError));
        Assert.Contains("scope", scopedError, StringComparison.OrdinalIgnoreCase);
    }
}
