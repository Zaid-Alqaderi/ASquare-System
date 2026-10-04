using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Domain.Abstractions.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace A.Square.InternalSystem.Identity.Api;

/// <summary>
/// Authorization policy for the API Ecosystem / Secret Management HTTP surface. D-045 limits every operation,
/// including metadata reads, to the active CEO. This authority is role-derived and is never grantable through
/// <c>Credentials.Administer</c> or another committee permission.
/// </summary>
public static class ApiEcosystemPolicies
{
    public const string CeoOnly = "Secret.CeoOnly";
}

/// <summary>Authorization policies for the Identity HTTP surface.</summary>
public static class IdentityApiPolicies
{
    /// <summary>
    /// The request was authenticated by <see cref="WorkerAuthenticationMiddleware"/> (worker bearer token). Applied to
    /// every <c>/internal-api</c> controller.
    /// </summary>
    public const string Worker = "Identity.Worker";

    /// <summary>
    /// Always denies. Applied to the <c>/api/v1</c> Identity administration controllers that perform no authorization
    /// of their own (they act on any employee id supplied by the caller). They were never reachable behind the former
    /// path allow-list and must stay unreachable until the Identity owner ratifies an authorization model for them.
    /// </summary>
    public const string NotExposed = "Identity.NotExposed";
}

public static class IdentityApiAuthorizationExtensions
{
    public static IServiceCollection AddIdentityApiAuthorization(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddSingleton<IAuthorizationHandler, WorkerAuthenticatedHandler>();
        services.AddScoped<IAuthorizationHandler, ActiveCeoHandler>();
        services.AddAuthorizationBuilder()
            .AddPolicy(IdentityApiPolicies.Worker, policy => policy.AddRequirements(new WorkerAuthenticatedRequirement()))
            .AddPolicy(IdentityApiPolicies.NotExposed, policy => policy.RequireAssertion(_ => false))
            .AddPolicy(ApiEcosystemPolicies.CeoOnly, policy => policy.AddRequirements(new ActiveCeoRequirement()));
        return services;
    }
}

internal sealed class WorkerAuthenticatedRequirement : IAuthorizationRequirement;

internal sealed class WorkerAuthenticatedHandler(IHttpContextAccessor httpContextAccessor)
    : AuthorizationHandler<WorkerAuthenticatedRequirement>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        WorkerAuthenticatedRequirement requirement)
    {
        if (httpContextAccessor.HttpContext?.Items[WorkerAuthenticationItems.WorkerId] is Guid)
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}

internal sealed class ActiveCeoRequirement : IAuthorizationRequirement;

internal sealed class ActiveCeoHandler(ICurrentEmployeeAccessor currentEmployee)
    : AuthorizationHandler<ActiveCeoRequirement>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        ActiveCeoRequirement requirement)
    {
        var employee = await currentEmployee.GetAsync();
        if (employee is not null
            && string.Equals(employee.EmploymentStatus, "Active", StringComparison.Ordinal)
            && employee.Roles.Any(role => string.Equals(role.RoleCode, RoleCodes.CEO, StringComparison.Ordinal)))
        {
            context.Succeed(requirement);
        }
    }
}

/// <summary>
/// Onboarding endpoints that exist only in the Development environment; every other environment answers 404, as
/// the former path allow-list did. Combine with <c>[AllowAnonymous]</c> because they are unauthenticated bootstrap
/// tooling in Development.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class DevelopmentOnlyAttribute : Attribute, IResourceFilter
{
    public void OnResourceExecuting(ResourceExecutingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var environment = context.HttpContext.RequestServices.GetRequiredService<IHostEnvironment>();
        if (!environment.IsDevelopment())
        {
            context.Result = new NotFoundResult();
        }
    }

    public void OnResourceExecuted(ResourceExecutedContext context)
    {
    }
}
