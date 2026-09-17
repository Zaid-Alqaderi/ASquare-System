namespace A.Square.InternalSystem.WebsiteIntegration;

public sealed class WebsiteApiOptions
{
    public const string SectionName = "WebsiteApi";

    public string BaseUrl { get; init; } = string.Empty;

    // Must remain false until PUBLIC_SITE_RECONCILIATION.md is approved and the
    // external management contract is ratified.
    public bool ManagementEnabled { get; init; }

    public int TimeoutSeconds { get; init; } = 15;

    public WebsiteApiAuthenticationOptions Authentication { get; init; } = new();

    public static bool IsSafeBaseUrl(string? value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri))
        {
            return false;
        }

        return uri.Scheme == Uri.UriSchemeHttps
            || (uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback);
    }
}

public sealed class WebsiteApiAuthenticationOptions
{
    public string Scope { get; init; } = string.Empty;
    public string? ManagedIdentityClientId { get; init; }
}

public interface IWebsiteApiRequestAuthenticator
{
    ValueTask<bool> AuthenticateAsync(HttpRequestMessage request, CancellationToken cancellationToken);
}

internal sealed class UnavailableWebsiteApiRequestAuthenticator : IWebsiteApiRequestAuthenticator
{
    public ValueTask<bool> AuthenticateAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken) => ValueTask.FromResult(false);
}
