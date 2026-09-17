using System.Net.Http.Headers;
using Azure.Core;
using Azure.Identity;

namespace A.Square.InternalSystem.WebsiteIntegration;

internal sealed class WorkloadIdentityWebsiteApiRequestAuthenticator : IWebsiteApiRequestAuthenticator
{
    private readonly TokenCredential _credential;
    private readonly string[] _scopes;

    public WorkloadIdentityWebsiteApiRequestAuthenticator(WebsiteApiAuthenticationOptions options)
    {
        _scopes = [options.Scope];
        _credential = new DefaultAzureCredential(new DefaultAzureCredentialOptions
        {
            ManagedIdentityClientId = string.IsNullOrWhiteSpace(options.ManagedIdentityClientId)
                ? null
                : options.ManagedIdentityClientId,
        });
    }

    public async ValueTask<bool> AuthenticateAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        try
        {
            var token = await _credential.GetTokenAsync(new TokenRequestContext(_scopes), cancellationToken);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.Token);
            return !string.IsNullOrWhiteSpace(token.Token);
        }
        catch (CredentialUnavailableException)
        {
            return false;
        }
        catch (AuthenticationFailedException)
        {
            return false;
        }
    }
}

