using System.Security.Claims;
using System.Text.Encodings.Web;
using A.Square.InternalApi.Host;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace A.Square.InternalApi.FunctionalTests;

internal sealed class TestInternalAuthenticationAdapter : IInternalAuthenticationAdapter
{
    public string ProviderName => "functional-test-only";
}

internal sealed class TestInternalAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    internal const string SchemeName = "InternalFunctionalTest";
    internal const string IdentityHeader = "X-ASquare-Test-Identity";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(IdentityHeader, out var identity)
            || string.IsNullOrWhiteSpace(identity))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, identity.ToString()),
            new Claim(ClaimTypes.Name, "Internal functional test actor"),
        };
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, SchemeName));
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, SchemeName)));
    }
}
