using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Identity.Application;
using A.Square.InternalSystem.Identity.Application.Ports;
using Microsoft.AspNetCore.Http;

namespace A.Square.InternalSystem.Host;

/// <summary>
/// The permanent request-identity adapter (D-035). It reads the <c>identity_access</c> JWT that Identity issues
/// (cookie, Bearer header, or a Chat hub access token), validates its signature and lifetime, and reports the
/// employee it names. The token's subject is <c>employees.id</c>, so no external identity provider and no
/// <c>employee_identity_links</c> row is involved. Whether that employee may act (Active, roles, scope) is decided
/// afterwards, from the database, by <see cref="ICurrentEmployeeContextResolver"/>.
/// </summary>
public sealed class HumanAccessExternalRequestIdentityAccessor(
    IHttpContextAccessor httpContextAccessor,
    IHumanAccessTokenValidator tokens,
    ICmsAccessTokenValidator cmsTokens,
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

        var now = timeProvider.GetUtcNow();
        var result = tokens.Validate(credential, now);
        if ((!result.Succeeded || result.Value is null) && context.Request.Path.StartsWithSegments("/api/v1/cms"))
        {
            // The CMS-scoped token (see HumanAccessAuthenticationHandler): valid only on the CMS routes.
            result = cmsTokens.Validate(credential, now);
        }

        if (!result.Succeeded || result.Value is null)
        {
            return ValueTask.FromResult(Anonymous);
        }

        // Provider and tenant are vestigial (D-035): nothing resolves through them any more. The subject is employees.id.
        return ValueTask.FromResult(new ExternalRequestIdentity(
            true,
            HumanAccess.TemporaryProvider,
            null,
            result.Value.EmployeeId.ToString("D")));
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
