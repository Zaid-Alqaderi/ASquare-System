using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace A.Square.InternalApi.Host;

internal static class InternalAuthenticationConfigurationGuard
{
    internal static async Task ThrowIfMissingAsync(IServiceProvider services)
    {
        var adapters = services.GetServices<IInternalAuthenticationAdapter>().ToArray();
        if (adapters.Length != 1 || string.IsNullOrWhiteSpace(adapters[0].ProviderName))
        {
            throw new InvalidOperationException(
                "The Internal API requires exactly one configured authentication adapter.");
        }

        var authentication = services.GetRequiredService<IOptions<AuthenticationOptions>>().Value;
        if (string.IsNullOrWhiteSpace(authentication.DefaultAuthenticateScheme)
            || string.IsNullOrWhiteSpace(authentication.DefaultChallengeScheme))
        {
            throw new InvalidOperationException(
                "The Internal API authentication adapter must configure authenticate and challenge schemes.");
        }

        var schemes = services.GetRequiredService<IAuthenticationSchemeProvider>();
        foreach (var schemeName in new[]
                 {
                     authentication.DefaultAuthenticateScheme,
                     authentication.DefaultChallengeScheme,
                 }.Distinct(StringComparer.Ordinal))
        {
            if (await schemes.GetSchemeAsync(schemeName) is null)
            {
                throw new InvalidOperationException(
                    "The Internal API authentication adapter references an unregistered scheme.");
            }
        }
    }
}
