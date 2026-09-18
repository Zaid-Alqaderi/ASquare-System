using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace A.Square.InternalSystem.Turnstile;

internal sealed class CloudflareTurnstileVerifier(
    IHttpClientFactory httpClientFactory,
    IConfiguration configuration,
    IOptions<TurnstileOptions> options,
    ILogger<CloudflareTurnstileVerifier> logger) : ITurnstileVerifier
{
    public const string HttpClientName = "cloudflare-turnstile";

    public async Task<TurnstileVerificationOutcome> VerifyAsync(
        string token,
        string? remoteIp,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return TurnstileVerificationOutcome.Invalid;
        }

        var secret = configuration[$"{TurnstileOptions.SectionName}:SecretKey"];
        var verifyUrl = options.Value.VerifyUrl;
        if (string.IsNullOrWhiteSpace(secret) || string.IsNullOrWhiteSpace(verifyUrl))
        {
            return TurnstileVerificationOutcome.Unavailable;
        }

        try
        {
            var client = httpClientFactory.CreateClient(HttpClientName);
            using var content = new FormUrlEncodedContent(BuildForm(secret, token, remoteIp));
            using var response = await client.PostAsync(verifyUrl, content, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning(
                    "Turnstile siteverify returned HTTP {StatusCode}.",
                    (int)response.StatusCode);
                return TurnstileVerificationOutcome.Unavailable;
            }

            var payload = await response.Content.ReadFromJsonAsync<SiteverifyResponse>(
                cancellationToken);
            if (payload is null)
            {
                return TurnstileVerificationOutcome.Unavailable;
            }

            return payload.Success
                ? TurnstileVerificationOutcome.Success
                : TurnstileVerificationOutcome.Invalid;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            logger.LogWarning(ex, "Turnstile siteverify failed.");
            return TurnstileVerificationOutcome.Unavailable;
        }
    }

    private static List<KeyValuePair<string, string>> BuildForm(
        string secret,
        string token,
        string? remoteIp)
    {
        var fields = new List<KeyValuePair<string, string>>
        {
            new("secret", secret),
            new("response", token),
        };
        if (!string.IsNullOrWhiteSpace(remoteIp))
        {
            fields.Add(new("remoteip", remoteIp));
        }

        return fields;
    }

    private sealed class SiteverifyResponse
    {
        [JsonPropertyName("success")]
        public bool Success { get; set; }
    }
}
