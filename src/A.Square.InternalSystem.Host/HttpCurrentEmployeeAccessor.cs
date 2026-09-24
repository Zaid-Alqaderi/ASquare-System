using System.Security.Claims;
using A.Square.InternalSystem.Application.Abstractions;

namespace A.Square.InternalSystem.Host;

/// <summary>
/// Resolves the active employee for the current HTTP request from the authenticated principal
/// (same subject/provider claims the Chat actor resolver uses), falling back to the identity accessor.
/// </summary>
internal sealed class HttpCurrentEmployeeAccessor(
    IHttpContextAccessor httpContextAccessor,
    IExternalRequestIdentityAccessor identityAccessor,
    ICurrentEmployeeContextResolver employeeResolver) : ICurrentEmployeeAccessor
{
    public async Task<CurrentEmployeeAuthorizationContext?> GetAsync(CancellationToken cancellationToken = default)
    {
        var principal = httpContextAccessor.HttpContext?.User;
        if (principal?.Identity?.IsAuthenticated is not true)
        {
            return null;
        }

        var identity = IdentityFromPrincipal(principal)
            ?? await identityAccessor.ReadAsync(cancellationToken);
        return identity.IsAuthenticated
            ? await employeeResolver.ResolveAsync(identity, cancellationToken)
            : null;
    }

    private static ExternalRequestIdentity? IdentityFromPrincipal(ClaimsPrincipal principal)
    {
        var subject = principal.FindFirst("sub")?.Value;
        var provider = principal.FindFirst("identity_provider")?.Value;
        return string.IsNullOrWhiteSpace(subject) || string.IsNullOrWhiteSpace(provider)
            ? null
            : new ExternalRequestIdentity(true, provider, principal.FindFirst("tid")?.Value, subject);
    }
}
