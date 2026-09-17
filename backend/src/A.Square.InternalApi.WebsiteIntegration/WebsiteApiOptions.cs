namespace A.Square.InternalApi.WebsiteIntegration;

public sealed class WebsiteApiOptions
{
    public const string SectionName = "WebsiteApi";

    public string BaseUrl { get; init; } = string.Empty;

    public int TimeoutSeconds { get; init; } = 15;

    public WebsiteApiAuthenticationOptions Authentication { get; init; } = new();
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
