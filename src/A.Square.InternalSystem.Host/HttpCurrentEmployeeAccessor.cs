using A.Square.InternalSystem.Application.Abstractions;
using Microsoft.AspNetCore.Http;

namespace A.Square.InternalSystem.Host;

internal sealed class HttpCurrentEmployeeAccessor(
    IHttpContextAccessor httpContextAccessor,
    IExternalRequestIdentityAccessor identityAccessor,
    ICurrentEmployeeContextResolver employeeResolver) : ICurrentEmployeeAccessor
{
    public async ValueTask<CurrentEmployeeAuthorizationContext?> GetAsync(
        CancellationToken cancellationToken = default)
    {
        var principal = httpContextAccessor.HttpContext?.User;
        if (principal?.Identity?.IsAuthenticated is not true)
        {
            return null;
        }

        var identity = IdentityFromPrincipal(principal)
            ?? await identityAccessor.ReadAsync(cancellationToken);
        return await employeeResolver.ResolveAsync(identity, cancellationToken);
    }

    private static ExternalRequestIdentity? IdentityFromPrincipal(System.Security.Claims.ClaimsPrincipal principal)
    {
        var subject = principal.FindFirst("sub")?.Value;
        var provider = principal.FindFirst("identity_provider")?.Value;
        return string.IsNullOrWhiteSpace(subject) || string.IsNullOrWhiteSpace(provider)
            ? null
            : new ExternalRequestIdentity(true, provider, principal.FindFirst("tid")?.Value, subject);
    }
}
