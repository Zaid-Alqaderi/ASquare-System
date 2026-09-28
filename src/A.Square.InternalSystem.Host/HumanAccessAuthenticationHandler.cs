using System.Globalization;
using System.Security.Claims;
using System.Text.Encodings.Web;
using A.Square.InternalSystem.Identity.Application;
using A.Square.InternalSystem.Identity.Application.Ports;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace A.Square.InternalSystem.Host;

/// <summary>
/// Auth-native scheme for Identity human-access JWTs (cookie or Bearer), including
/// SignalR hub access_token values redacted into Items.
/// </summary>
internal sealed class HumanAccessAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IHumanAccessTokenValidator tokens,
    ICmsAccessTokenValidator cmsTokens,
    TimeProvider timeProvider) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "HumanAccess";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!TryReadCredential(out var credential))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var now = timeProvider.GetUtcNow();
        var result = tokens.Validate(credential, now);
        if ((!result.Succeeded || result.Value is null) && Request.Path.StartsWithSegments("/api/v1/cms"))
        {
            // The CMS deployment acts for the employee with a token that is valid ONLY here: it carries a different
            // purpose and audience, so it cannot authenticate any other route, and the CMS routes still apply the
            // CEO / Administration check to the employee it names.
            result = cmsTokens.Validate(credential, now);
        }

        if (!result.Succeeded || result.Value is null)
        {
            return Task.FromResult(AuthenticateResult.Fail(result.Error?.Message ?? "Invalid human access token."));
        }

        var employeeId = result.Value.EmployeeId.ToString("D");
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, employeeId),
            new("sub", employeeId),
            new("identity_provider", HumanAccess.TemporaryProvider),
            new(
                "exp",
                result.Value.ExpiresAt.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture)),
        };
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, SchemeName));
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, SchemeName)));
    }

    private bool TryReadCredential(out string credential)
    {
        if (ChatHubAccessToken.TryGet(Context, out var hubToken) && !string.IsNullOrEmpty(hubToken))
        {
            credential = hubToken;
            return true;
        }

        if (Request.Cookies.TryGetValue(HumanAccess.AccessCookieName, out var cookie)
            && !string.IsNullOrWhiteSpace(cookie))
        {
            credential = cookie;
            return true;
        }

        var header = Request.Headers.Authorization.ToString();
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

internal static class HumanAccessAuthenticationServiceCollectionExtensions
{
    public static AuthenticationBuilder AddHumanAccessAuthentication(this IServiceCollection services)
    {
        return services.AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = HumanAccessAuthenticationHandler.SchemeName;
                options.DefaultChallengeScheme = HumanAccessAuthenticationHandler.SchemeName;
            })
            .AddScheme<AuthenticationSchemeOptions, HumanAccessAuthenticationHandler>(
                HumanAccessAuthenticationHandler.SchemeName,
                _ => { });
    }
}
