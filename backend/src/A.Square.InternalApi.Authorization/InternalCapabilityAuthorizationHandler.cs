using Microsoft.AspNetCore.Authorization;

namespace A.Square.InternalApi.Authorization;

internal sealed class InternalCapabilityAuthorizationHandler(ICurrentActorAccessor currentActor) :
    AuthorizationHandler<InternalCapabilityRequirement>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        InternalCapabilityRequirement requirement)
    {
        var actor = await currentActor.GetCurrentAsync();
        if (actor is null || !BusinessCapabilityMatrix.Allows(actor.BusinessRole, requirement.Capability))
        {
            return;
        }

        if (!InternalCapabilities.RequiresDepartmentResource(requirement.Capability))
        {
            context.Succeed(requirement);
            return;
        }

        if (context.Resource is IDepartmentAuthorizationResource resource
            && resource.DepartmentId != Guid.Empty
            && actor.DepartmentIds.Contains(resource.DepartmentId))
        {
            context.Succeed(requirement);
        }
    }
}
