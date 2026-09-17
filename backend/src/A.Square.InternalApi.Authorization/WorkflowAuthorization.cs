using Microsoft.AspNetCore.Authorization;

namespace A.Square.InternalApi.Authorization;

public static class WorkflowPolicyNames
{
    private const string Prefix = "Workflow.";

    public static IReadOnlyList<string> All { get; } =
        Enum.GetValues<WorkflowApplicationRole>().Select(For).ToArray();

    public static string For(WorkflowApplicationRole applicationRole)
    {
        if (!Enum.IsDefined(applicationRole))
        {
            throw new ArgumentOutOfRangeException(nameof(applicationRole));
        }

        return Prefix + applicationRole;
    }
}

public sealed record WorkflowRoleRequirement(WorkflowApplicationRole ApplicationRole) :
    IAuthorizationRequirement;

internal sealed class WorkflowRoleAuthorizationHandler(ICurrentActorAccessor currentActor) :
    AuthorizationHandler<WorkflowRoleRequirement>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        WorkflowRoleRequirement requirement)
    {
        if (context.Resource is not IDepartmentAuthorizationResource resource
            || resource.DepartmentId == Guid.Empty)
        {
            return;
        }

        var actor = await currentActor.GetCurrentAsync();
        if (actor?.WorkflowScopes.Any(scope =>
                scope.DepartmentId == resource.DepartmentId
                && WorkflowRoleMatrix.Allows(scope.ApplicationRole, requirement.ApplicationRole)) is true)
        {
            context.Succeed(requirement);
        }
    }
}

public static class WorkflowRoleMatrix
{
    public static bool Allows(
        WorkflowApplicationRole assignedRole,
        WorkflowApplicationRole requiredRole) => assignedRole == requiredRole
        || assignedRole is WorkflowApplicationRole.CareerDecisionManager
            && requiredRole is WorkflowApplicationRole.CareerReviewer
        || assignedRole is WorkflowApplicationRole.ServiceRequestDecisionManager
            && requiredRole is WorkflowApplicationRole.ServiceRequestReviewer;
}
