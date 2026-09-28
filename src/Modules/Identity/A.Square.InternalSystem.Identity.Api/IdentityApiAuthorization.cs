using A.Square.InternalSystem.Application.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace A.Square.InternalSystem.Identity.Api;

/// <summary>
/// Authorization policies for the Secret Management HTTP surface. Every policy resolves to "authenticated employee"
/// today, matching the same interim state as every other employee-facing Identity endpoint (see
/// <c>WebsiteApiClientController</c>: role-based access is deferred project-wide). Named separately per spec so
/// real RBAC can be layered in later without touching call sites.
/// </summary>
public static class SecretsApiPolicies
{
    public const string Read = "Secret.Read";
    public const string Create = "Secret.Create";
    public const string Rotate = "Secret.Rotate";
    public const string Revoke = "Secret.Revoke";
    public const string Reveal = "Secret.Reveal";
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
        services.AddSingleton<IAuthorizationHandler, AuthenticatedEmployeeHandler>();
        services.AddAuthorizationBuilder()
            .AddPolicy(IdentityApiPolicies.Worker, policy => policy.AddRequirements(new WorkerAuthenticatedRequirement()))
            .AddPolicy(IdentityApiPolicies.NotExposed, policy => policy.RequireAssertion(_ => false))
            .AddPolicy(SecretsApiPolicies.Read, policy => policy.AddRequirements(new AuthenticatedEmployeeRequirement()))
            .AddPolicy(SecretsApiPolicies.Create, policy => policy.AddRequirements(new AuthenticatedEmployeeRequirement()))
            .AddPolicy(SecretsApiPolicies.Rotate, policy => policy.AddRequirements(new AuthenticatedEmployeeRequirement()))
            .AddPolicy(SecretsApiPolicies.Revoke, policy => policy.AddRequirements(new AuthenticatedEmployeeRequirement()))
            .AddPolicy(SecretsApiPolicies.Reveal, policy => policy.AddRequirements(new AuthenticatedEmployeeRequirement()));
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

/// <summary>Succeeds when <see cref="IExternalRequestIdentityAccessor"/> reports a verified identity (any signed-in employee).</summary>
internal sealed class AuthenticatedEmployeeRequirement : IAuthorizationRequirement;

internal sealed class AuthenticatedEmployeeHandler(IExternalRequestIdentityAccessor identityAccessor)
    : AuthorizationHandler<AuthenticatedEmployeeRequirement>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        AuthenticatedEmployeeRequirement requirement)
    {
        var identity = await identityAccessor.ReadAsync();
        if (identity.IsAuthenticated)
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
