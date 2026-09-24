using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Identity.Api;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;

namespace A.Square.InternalSystem.Host;

/// <summary>
/// Succeeds when <see cref="IExternalRequestIdentityAccessor"/> reports a verified identity. Module handlers resolve
/// the caller through the same accessor, so this policy and the in-handler check can never disagree about who is
/// authenticated (and it keeps working unchanged when the temporary human-JWT accessor is replaced).
/// </summary>
internal sealed class AuthenticatedInternalUserHandler(IExternalRequestIdentityAccessor identityAccessor)
    : AuthorizationHandler<AuthenticatedInternalUserRequirement>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        AuthenticatedInternalUserRequirement requirement)
    {
        var identity = await identityAccessor.ReadAsync();
        if (identity.IsAuthenticated)
        {
            context.Succeed(requirement);
        }
    }
}

internal sealed class AuthenticatedInternalUserRequirement : IAuthorizationRequirement;

/// <summary>
/// ASP.NET Core also applies the fallback policy to requests that matched no endpoint (and to the synthetic "405"
/// endpoint), so an anonymous caller would get 401 for a route that does not exist. When the fallback policy alone
/// rejects a request, answer 404 instead, exactly as if the route were not mapped. Endpoints that carry their own
/// authorization metadata keep the standard 401/403 behavior.
/// </summary>
internal sealed class UnmappedRouteAuthorizationResultHandler : IAuthorizationMiddlewareResultHandler
{
    private readonly AuthorizationMiddlewareResultHandler inner = new();

    public Task HandleAsync(
        RequestDelegate next,
        HttpContext context,
        AuthorizationPolicy policy,
        PolicyAuthorizationResult authorizeResult)
    {
        if (!authorizeResult.Succeeded && !HasExplicitAuthorizationMetadata(context.GetEndpoint()))
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return Task.CompletedTask;
        }

        return inner.HandleAsync(next, context, policy, authorizeResult);
    }

    private static bool HasExplicitAuthorizationMetadata(Endpoint? endpoint) =>
        endpoint is not null
        && (endpoint.Metadata.GetMetadata<IAuthorizeData>() is not null
            || endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null);
}

internal static class InternalAuthorizationServiceCollectionExtensions
{
    /// <summary>
    /// Deny-by-default: every endpoint that carries no explicit authorization metadata falls back to
    /// <see cref="InternalAuthorizationPolicies.AuthenticatedInternalUser"/>. Public endpoints must opt out with
    /// an explicit <c>[AllowAnonymous]</c> / <c>AllowAnonymous()</c>.
    /// </summary>
    public static IServiceCollection AddInternalAuthorization(this IServiceCollection services)
    {
        services.AddSingleton<IAuthorizationHandler, AuthenticatedInternalUserHandler>();
        services.AddSingleton<IAuthorizationMiddlewareResultHandler, UnmappedRouteAuthorizationResultHandler>();
        services.AddIdentityApiAuthorization();
        services.AddAuthorizationBuilder()
            .AddPolicy(
                InternalAuthorizationPolicies.AuthenticatedInternalUser,
                policy => policy.AddRequirements(new AuthenticatedInternalUserRequirement()))
            .SetFallbackPolicy(new AuthorizationPolicyBuilder()
                .AddRequirements(new AuthenticatedInternalUserRequirement())
                .Build());
        return services;
    }
}
