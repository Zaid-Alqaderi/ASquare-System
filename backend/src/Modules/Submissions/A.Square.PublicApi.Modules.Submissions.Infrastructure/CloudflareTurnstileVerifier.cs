using System.Net.Http.Headers;

using System.Text.Json;

using System.Text.Json.Serialization;

using A.Square.PublicApi.Modules.Submissions.Application;

using Microsoft.Extensions.Hosting;

using Microsoft.Extensions.Logging;

using Microsoft.Extensions.Options;



namespace A.Square.PublicApi.Modules.Submissions.Infrastructure;



internal sealed class CloudflareTurnstileVerifier : ITurnstileVerifier

{

    public const string HttpClientName = "TurnstileSiteverify";



    private readonly HttpClient _httpClient;

    private readonly SubmissionsOptions _options;

    private readonly IHostEnvironment _environment;

    private readonly ILogger<CloudflareTurnstileVerifier> _logger;



    public CloudflareTurnstileVerifier(

        HttpClient httpClient,

        IOptions<SubmissionsOptions> options,

        IHostEnvironment environment,

        ILogger<CloudflareTurnstileVerifier> logger)

    {

        _httpClient = httpClient;

        _options = options.Value;

        _environment = environment;

        _logger = logger;

    }



    public async Task VerifyAsync(

        string token,

        string expectedAction,

        CancellationToken cancellationToken)

    {

        if (string.IsNullOrWhiteSpace(_options.Turnstile.Secret))

        {

            throw SubmissionException.DependencyUnavailable();

        }



        if (!Uri.TryCreate(_options.Turnstile.SiteverifyUri, UriKind.Absolute, out var siteverifyUri)

            || siteverifyUri.Scheme != Uri.UriSchemeHttps)

        {

            throw SubmissionException.DependencyUnavailable();

        }



        if (_environment.IsProduction() && !TurnstileSiteverify.IsCanonicalProductionUri(siteverifyUri))

        {

            _logger.LogWarning("Turnstile Siteverify URI is not the locked production endpoint.");

            throw SubmissionException.DependencyUnavailable();

        }



        using var content = new FormUrlEncodedContent(

            new Dictionary<string, string>

            {

                ["secret"] = _options.Turnstile.Secret,

                ["response"] = token,

            });

        content.Headers.ContentType = MediaTypeHeaderValue.Parse("application/x-www-form-urlencoded");



        HttpResponseMessage response;

        try

        {

            response = await _httpClient.PostAsync(

                siteverifyUri,

                content,

                cancellationToken);

        }

        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)

        {

            _logger.LogWarning("Turnstile Siteverify timed out.");

            throw SubmissionException.DependencyUnavailable();

        }

        catch (HttpRequestException)

        {

            _logger.LogWarning("Turnstile Siteverify transport failed.");

            throw SubmissionException.DependencyUnavailable();

        }



        using (response)

        {

            if (!response.IsSuccessStatusCode)

            {

                _logger.LogWarning("Turnstile Siteverify returned a provider failure.");

                throw SubmissionException.DependencyUnavailable();

            }



            string body;

            try

            {

                body = await response.Content.ReadAsStringAsync(cancellationToken);

            }

            catch (Exception)

            {

                throw SubmissionException.DependencyUnavailable();

            }



            SiteverifyPayload payload;

            try

            {

                payload = JsonSerializer.Deserialize<SiteverifyPayload>(

                    body,

                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true })

                    ?? throw new JsonException("Empty Siteverify payload.");

            }

            catch (JsonException)

            {

                _logger.LogWarning("Turnstile Siteverify returned a malformed payload.");

                throw SubmissionException.DependencyUnavailable();

            }



            if (!payload.Success)

            {

                throw SubmissionException.Validation("The Turnstile token is invalid.");

            }



            if (!string.Equals(payload.Action, expectedAction, StringComparison.Ordinal))

            {

                throw SubmissionException.Validation("The Turnstile token is invalid.");

            }



            if (string.IsNullOrWhiteSpace(payload.ChallengeTs)

                || !DateTimeOffset.TryParse(payload.ChallengeTs, out var challengedAt)

                || DateTimeOffset.UtcNow - challengedAt > TimeSpan.FromSeconds(300)

                || challengedAt > DateTimeOffset.UtcNow + TimeSpan.FromMinutes(1))

            {

                throw SubmissionException.Validation("The Turnstile token is invalid.");

            }



            var expectedHostnames = ConfigurationSubmissionReadiness.GetNormalizedTurnstileHostnames(_options);

            if (expectedHostnames.Count > 0)

            {

                var responseHostname = payload.Hostname?.Trim().ToLowerInvariant();

                if (string.IsNullOrWhiteSpace(responseHostname)

                    || !expectedHostnames.Contains(responseHostname, StringComparer.Ordinal))

                {

                    throw SubmissionException.Validation("The Turnstile token is invalid.");

                }

            }

        }

    }



    private sealed class SiteverifyPayload

    {

        public bool Success { get; set; }



        public string? Action { get; set; }



        public string? Hostname { get; set; }



        [JsonPropertyName("challenge_ts")]

        public string? ChallengeTs { get; set; }

    }

}
