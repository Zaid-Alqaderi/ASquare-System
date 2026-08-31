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
