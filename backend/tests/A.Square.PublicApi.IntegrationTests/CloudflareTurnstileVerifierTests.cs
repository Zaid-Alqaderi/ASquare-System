using A.Square.PublicApi.Modules.Submissions.Application;

using A.Square.PublicApi.Modules.Submissions.Infrastructure;

using Microsoft.Extensions.Hosting;

using Microsoft.Extensions.Logging.Abstractions;

using Microsoft.Extensions.Options;



namespace A.Square.PublicApi.IntegrationTests;



public sealed class CloudflareTurnstileVerifierTests

{

    [Fact]

    public async Task Successful_siteverify_requires_matching_action_hostname_and_fresh_challenge()

    {

        var handler = new FakeTurnstileHandler

        {

            Json = $$"""

                {"success":true,"action":"service-request","hostname":"asquare.test","challenge_ts":"{{DateTimeOffset.UtcNow:O}}"}

                """,

        };

        var verifier = CreateVerifier(handler, expectedHost: "asquare.test");

        await verifier.VerifyAsync("token-value", TurnstileActions.ServiceRequest, CancellationToken.None);

    }



    [Fact]

    public async Task Wrong_action_fails_closed()

    {

        var handler = new FakeTurnstileHandler

        {

            Json = $$"""

                {"success":true,"action":"career-application","hostname":"asquare.test","challenge_ts":"{{DateTimeOffset.UtcNow:O}}"}

                """,

        };

        var verifier = CreateVerifier(handler, expectedHost: "asquare.test");

        var exception = await Assert.ThrowsAsync<SubmissionException>(

            () => verifier.VerifyAsync("token-value", TurnstileActions.ServiceRequest, CancellationToken.None));

        Assert.Equal(SubmissionErrorCodes.Validation, exception.ErrorCode);

    }



    [Fact]

    public async Task Malformed_json_fails_closed()

    {

        var handler = new FakeTurnstileHandler { Json = "not-json" };

        var verifier = CreateVerifier(handler);

        var exception = await Assert.ThrowsAsync<SubmissionException>(

            () => verifier.VerifyAsync("token-value", TurnstileActions.ServiceRequest, CancellationToken.None));

        Assert.Equal(SubmissionErrorCodes.DependencyUnavailable, exception.ErrorCode);

    }



    [Fact]

    public async Task Transport_error_fails_closed()

    {

        var handler = new FakeTurnstileHandler { ThrowTransport = true };

        var verifier = CreateVerifier(handler);

        var exception = await Assert.ThrowsAsync<SubmissionException>(

            () => verifier.VerifyAsync("token-value", TurnstileActions.ServiceRequest, CancellationToken.None));

        Assert.Equal(SubmissionErrorCodes.DependencyUnavailable, exception.ErrorCode);

    }



    [Fact]

    public async Task Successful_career_action_is_accepted()

    {

        var handler = new FakeTurnstileHandler

        {

            Json = $$"""

                {"success":true,"action":"career-application","hostname":"asquare.test","challenge_ts":"{{DateTimeOffset.UtcNow:O}}"}

                """,

        };

        var verifier = CreateVerifier(handler, expectedHost: "asquare.test");

        await verifier.VerifyAsync("token-value", TurnstileActions.CareerApplication, CancellationToken.None);

    }



    [Fact]

    public async Task Timeout_fails_closed()

    {

        var handler = new FakeTurnstileHandler { Delay = TimeSpan.FromSeconds(2) };

        var options = Options.Create(

            new SubmissionsOptions

            {

                Turnstile =

                {

                    Secret = "test-secret",

                    SiteverifyUri = TurnstileSiteverify.CanonicalProductionUri,

                    TimeoutSeconds = 5,

                },

            });

        var client = new HttpClient(handler) { Timeout = TimeSpan.FromMilliseconds(200) };

        var verifier = new CloudflareTurnstileVerifier(

            client,

            options,

            new FakeHostEnvironment(),

            NullLogger<CloudflareTurnstileVerifier>.Instance);

        var exception = await Assert.ThrowsAsync<SubmissionException>(

            () => verifier.VerifyAsync("token-value", TurnstileActions.ServiceRequest, CancellationToken.None));

        Assert.Equal(SubmissionErrorCodes.DependencyUnavailable, exception.ErrorCode);

    }



    [Fact]

    public async Task Stale_challenge_timestamp_is_rejected()

    {

        var handler = new FakeTurnstileHandler

        {

            Json = $$"""

                {"success":true,"action":"service-request","hostname":"asquare.test","challenge_ts":"{{DateTimeOffset.UtcNow.AddMinutes(-10):O}}"}

                """,

        };

        var verifier = CreateVerifier(handler, expectedHost: "asquare.test");

        await Assert.ThrowsAsync<SubmissionException>(

            () => verifier.VerifyAsync("token-value", TurnstileActions.ServiceRequest, CancellationToken.None));

    }



    [Fact]

    public async Task Production_rejects_non_canonical_siteverify_uri()

    {

        var handler = new FakeTurnstileHandler

        {

            Json = $$"""

                {"success":true,"action":"service-request","hostname":"asquare.test","challenge_ts":"{{DateTimeOffset.UtcNow:O}}"}

                """,

        };

        var options = Options.Create(

            new SubmissionsOptions

            {

                Turnstile =

                {

                    Secret = "test-secret",

                    SiteverifyUri = "https://challenges.cloudflare.com/turnstile/v0/siteverify?extra=1",

                    TimeoutSeconds = 5,

                    ExpectedHostnames = ["asquare.test"],

                },

            });

        var client = new HttpClient(handler);

        var verifier = new CloudflareTurnstileVerifier(

            client,

            options,

            new FakeHostEnvironment { EnvironmentName = Environments.Production },

            NullLogger<CloudflareTurnstileVerifier>.Instance);



        var exception = await Assert.ThrowsAsync<SubmissionException>(

            () => verifier.VerifyAsync("token-value", TurnstileActions.ServiceRequest, CancellationToken.None));

        Assert.Equal(SubmissionErrorCodes.DependencyUnavailable, exception.ErrorCode);

        Assert.Equal(0, handler.RequestCount);

    }



    private static CloudflareTurnstileVerifier CreateVerifier(

        HttpMessageHandler handler,

        string? expectedHost = null)

    {

        var options = Options.Create(

            new SubmissionsOptions

            {

                Turnstile =

                {

                    Secret = "test-secret",

                    SiteverifyUri = TurnstileSiteverify.CanonicalProductionUri,

                    TimeoutSeconds = 5,

                    ExpectedHostnames = expectedHost is null ? [] : [expectedHost],

                },

            });

        var client = new HttpClient(handler);

        return new CloudflareTurnstileVerifier(

            client,

            options,

            new FakeHostEnvironment(),

            NullLogger<CloudflareTurnstileVerifier>.Instance);

    }



    private sealed class FakeHostEnvironment : IHostEnvironment

    {

        public string EnvironmentName { get; set; } = Environments.Development;



        public string ApplicationName { get; set; } = "test";



        public string ContentRootPath { get; set; } = ".";



        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } =

            new Microsoft.Extensions.FileProviders.NullFileProvider();

    }



    private sealed class FakeTurnstileHandler : HttpMessageHandler

    {

        public string Json { get; set; } = """{"success":false}""";



        public bool ThrowTransport { get; set; }



        public TimeSpan? Delay { get; set; }



        public int RequestCount { get; private set; }



        protected override async Task<HttpResponseMessage> SendAsync(

            HttpRequestMessage request,

            CancellationToken cancellationToken)

        {

            RequestCount++;

            if (Delay is not null)

            {

                await Task.Delay(Delay.Value, cancellationToken);

            }



            if (ThrowTransport)

            {

                throw new HttpRequestException("transport failed");

            }



            return new HttpResponseMessage(System.Net.HttpStatusCode.OK)

            {

                Content = new StringContent(Json),

            };

        }

    }

}
