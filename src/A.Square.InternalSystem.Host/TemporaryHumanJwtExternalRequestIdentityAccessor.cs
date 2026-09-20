using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Identity.Application;
using A.Square.InternalSystem.Identity.Application.Ports;
using Microsoft.AspNetCore.Http;

namespace A.Square.InternalSystem.Host;

/// <summary>
/// Temporary stand-in for Cloudflare Access / Access Portal. Reads the Identity-issued
/// Human JWT cookie and will be replaced by the ratified external identity accessor.
/// </summary>
public sealed class TemporaryHumanJwtExternalRequestIdentityAccessor(
    IHttpContextAccessor httpContextAccessor,
    IHumanAccessTokenValidator tokens,
    TimeProvider timeProvider) : IExternalRequestIdentityAccessor
{
    private static readonly ExternalRequestIdentity Anonymous = new(false, null, null, null);

    public ValueTask<ExternalRequestIdentity> ReadAsync(CancellationToken cancellationToken = default)
    {
        var context = httpContextAccessor.HttpContext;
        if (context is null)
        {
            return ValueTask.FromResult(Anonymous);
        }

        if (!TryReadCredential(context, out var credential))
        {
            return ValueTask.FromResult(Anonymous);
        }

        var result = tokens.Validate(credential, timeProvider.GetUtcNow());
        if (!result.Succeeded || result.Value is null)
        {
            return ValueTask.FromResult(Anonymous);
        }

        return ValueTask.FromResult(new ExternalRequestIdentity(
            true,
            HumanAccess.TemporaryProvider,
            null,
            result.Value.EmployeeId.ToString()));
    }

    private static bool TryReadCredential(HttpContext context, out string credential)
    {
        if (ChatHubAccessToken.TryGet(context, out var hubToken) && !string.IsNullOrEmpty(hubToken))
        {
            credential = hubToken;
            return true;
        }

        var request = context.Request;
        if (request.Cookies.TryGetValue(HumanAccess.AccessCookieName, out var cookie)
            && !string.IsNullOrWhiteSpace(cookie))
        {
            credential = cookie;
            return true;
        }

        var header = request.Headers.Authorization.ToString();
        const string prefix = "Bearer ";
        if (header.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            credential = header[prefix.Length..].Trim();
            return credential.Length > 0;
        }

        credential = string.Empty;
        return false;
    }
}
