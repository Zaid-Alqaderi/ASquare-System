namespace A.Square.InternalSystem.Authorization;

public enum WorkflowApplicationRole
{
    CareerReviewer = 1,
    CareerDecisionManager = 2,
    ServiceRequestReviewer = 3,
    ServiceRequestDecisionManager = 4,
    SubmissionAuditor = 5,
    PrivacyOperator = 6,
}

public sealed record WorkflowCapabilityScope(
    WorkflowApplicationRole ApplicationRole,
    Guid DepartmentId,
    Guid ScopeGroupId);

