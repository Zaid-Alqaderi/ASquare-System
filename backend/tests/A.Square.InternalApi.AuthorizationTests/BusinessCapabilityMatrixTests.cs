using A.Square.InternalApi.Authorization;

namespace A.Square.InternalApi.AuthorizationTests;

public sealed class BusinessCapabilityMatrixTests
{
    [Fact]
    public void Unknown_role_and_capability_are_denied()
    {
        Assert.False(BusinessCapabilityMatrix.Allows((BusinessRole)999, InternalCapabilities.ChatUse));
        Assert.False(BusinessCapabilityMatrix.Allows(BusinessRole.ChiefExecutiveOfficer, "Unknown.Manage"));
    }

    [Fact]
    public void Business_roles_do_not_imply_workflow_roles()
    {
        Assert.DoesNotContain("CareerReviewer", InternalCapabilities.All);
        Assert.DoesNotContain("ServiceRequestDecisionManager", InternalCapabilities.All);
        Assert.Equal(6, Enum.GetValues<WorkflowApplicationRole>().Length);
    }

    [Theory]
    [InlineData(BusinessRole.Employee, InternalCapabilities.ChatUse, true)]
    [InlineData(BusinessRole.Employee, InternalCapabilities.ContentManage, false)]
    [InlineData(BusinessRole.Head, InternalCapabilities.CareerOpportunityManage, true)]
    [InlineData(BusinessRole.Head, InternalCapabilities.ServiceManage, true)]
    [InlineData(BusinessRole.Head, InternalCapabilities.CareerApplicationRead, false)]
    [InlineData(BusinessRole.Head, InternalCapabilities.ServiceRequestRead, false)]
    [InlineData(BusinessRole.Head, InternalCapabilities.ContentManage, false)]
    [InlineData(BusinessRole.GlobalAdministrator, InternalCapabilities.ContentManage, true)]
    [InlineData(BusinessRole.GlobalAdministrator, InternalCapabilities.CareerOpportunityManage, false)]
    [InlineData(BusinessRole.GlobalAdministrator, InternalCapabilities.ServiceManage, false)]
    [InlineData(BusinessRole.ChiefExecutiveOfficer, InternalCapabilities.CareerApplicationManage, true)]
    [InlineData(BusinessRole.ChiefExecutiveOfficer, InternalCapabilities.ServiceRequestManage, true)]
    public void New_business_role_matrix_matches_requirements(
        BusinessRole role,
        string capability,
        bool expected)
    {
        Assert.Equal(expected, BusinessCapabilityMatrix.Allows(role, capability));
    }

    [Theory]
    [InlineData(WorkflowApplicationRole.CareerDecisionManager, WorkflowApplicationRole.CareerReviewer, true)]
    [InlineData(WorkflowApplicationRole.CareerReviewer, WorkflowApplicationRole.CareerDecisionManager, false)]
    [InlineData(WorkflowApplicationRole.ServiceRequestDecisionManager, WorkflowApplicationRole.ServiceRequestReviewer, true)]
    [InlineData(WorkflowApplicationRole.SubmissionAuditor, WorkflowApplicationRole.SubmissionAuditor, true)]
    [InlineData(WorkflowApplicationRole.PrivacyOperator, WorkflowApplicationRole.CareerReviewer, false)]
    public void Workflow_inheritance_is_limited_to_the_matching_decision_manager(
        WorkflowApplicationRole assigned,
        WorkflowApplicationRole required,
        bool expected)
    {
        Assert.Equal(expected, WorkflowRoleMatrix.Allows(assigned, required));
    }
}
