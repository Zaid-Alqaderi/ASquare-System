using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.InternalSystem.Authorization;

public static class InternalPolicyServiceCollectionExtensions
{
    public static IServiceCollection AddInternalAuthorization(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        var authorization = services.AddAuthorizationBuilder();
        foreach (var capability in InternalCapabilities.All)
        {
            authorization.AddPolicy(
                capability,
                policy => policy
                    .RequireAuthenticatedUser()
                    .AddRequirements(new InternalCapabilityRequirement(capability)));
        }

        foreach (var applicationRole in Enum.GetValues<WorkflowApplicationRole>())
        {
            authorization.AddPolicy(
                WorkflowPolicyNames.For(applicationRole),
                policy => policy
                    .RequireAuthenticatedUser()
                    .AddRequirements(new WorkflowRoleRequirement(applicationRole)));
        }

        services.AddScoped<IAuthorizationHandler, InternalCapabilityPolicyHandler>();
        services.AddScoped<IAuthorizationHandler, WorkflowRolePolicyHandler>();
        return services;
    }
}

