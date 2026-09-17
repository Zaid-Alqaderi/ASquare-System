using System.Net;
using System.Net.Http.Json;
using A.Square.InternalSystem.WebsiteIntegration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace A.Square.InternalSystem.FunctionalTests;

public sealed class WebsiteApiTransportTests
{
    [Fact]
    public async Task Forbidden_from_the_public_website_is_preserved_as_forbidden()
    {
        using var httpClient = new HttpClient(new ForbiddenHandler())
        {
            BaseAddress = new Uri("https://website.example.test"),
        };
        var transport = new WebsiteApiTransport(
            httpClient,
            new AcceptingAuthenticator(),
            Options.Create(new WebsiteApiOptions
            {
                BaseUrl = httpClient.BaseAddress!.ToString(),
                ManagementEnabled = true,
            }));

        var result = await transport.GetAsync<string>(
            "/api/internal-integration/v1/content/site",
            new WebsiteApiActor(
                Guid.NewGuid(),
                Guid.NewGuid(),
                "subject",
                "Test user",
                Guid.NewGuid().ToString("D")),
            TestContext.Current.CancellationToken);

        Assert.Equal(WebsiteApiOutcome.Forbidden, result.Outcome);
        Assert.Equal("ASQ-WEBSITE-FORBIDDEN", result.ErrorCode);
    }

    [Fact]
    public async Task Management_disabled_does_not_call_the_remote_website()
    {
        var handler = new CountingHandler();
        using var httpClient = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://website.example.test"),
        };
        var transport = new WebsiteApiTransport(
            httpClient,
            new AcceptingAuthenticator(),
            Options.Create(new WebsiteApiOptions
            {
                BaseUrl = httpClient.BaseAddress!.ToString(),
                ManagementEnabled = false,
            }));

        var result = await transport.SendAsync<string>(
            HttpMethod.Post,
            "/api/internal-integration/v1/content/site/draft",
            new { value = "draft" },
            new WebsiteApiActor(Guid.NewGuid(), Guid.NewGuid(), "subject", "Test user", Guid.NewGuid().ToString("D")),
            TestContext.Current.CancellationToken);

        Assert.Equal(WebsiteApiOutcome.Unavailable, result.Outcome);
        Assert.Equal("ASQ-WEBSITE-MANAGEMENT-NOT-APPROVED", result.ErrorCode);
        Assert.Equal(0, handler.CallCount);
    }

    [Fact]
    public async Task Management_requests_match_the_public_contract_and_forward_actor_context()
    {
        var handler = new CapturingHandler();
        using var httpClient = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://website.example.test"),
        };
        var actor = new WebsiteApiActor(
            Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"),
            Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"),
            "subject",
            "Test user",
            "correlation-id",
            "CEO",
            [Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc")],
            true);
        var transport = new WebsiteApiTransport(
            httpClient,
            new AcceptingAuthenticator(),
            Options.Create(new WebsiteApiOptions
            {
                BaseUrl = httpClient.BaseAddress!.ToString(),
                ManagementEnabled = true,
            }));

        var result = await transport.SendAsync<string>(
            HttpMethod.Post,
            "/api/internal-integration/v1/content/site/drafts",
            new { expectedVersion = 4, content = new { name = "A Square" } },
            actor,
            TestContext.Current.CancellationToken);

        Assert.Equal(WebsiteApiOutcome.Success, result.Outcome);
        Assert.Equal("ok", result.Value);
        Assert.Equal(HttpMethod.Post, handler.Method);
        Assert.Equal("/api/internal-integration/v1/content/site/drafts", handler.Path);
        Assert.Contains("expectedVersion", handler.Body, StringComparison.Ordinal);
        Assert.Equal("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa", handler.Headers["X-ASQ-Actor-Tenant-Id"]);
        Assert.Equal("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb", handler.Headers["X-ASQ-Actor-Object-Id"]);
        Assert.Equal("CEO", handler.Headers["X-ASQ-Actor-Business-Role"]);
        Assert.Equal("cccccccc-cccc-cccc-cccc-cccccccccccc", handler.Headers["X-ASQ-Actor-Departments"]);
        Assert.Equal("true", handler.Headers["X-ASQ-Actor-Committee"]);
        Assert.Equal("correlation-id", handler.Headers["X-Correlation-ID"]);
    }

    [Fact]
    public void Enabling_management_without_contract_configuration_fails_validation()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [$"{WebsiteApiOptions.SectionName}:ManagementEnabled"] = "true",
                [$"{WebsiteApiOptions.SectionName}:BaseUrl"] = string.Empty,
                [$"{WebsiteApiOptions.SectionName}:Authentication:Scope"] = string.Empty,
            })
            .Build();
        var services = new ServiceCollection();
        services.AddWebsiteApiIntegration(configuration);

        using var provider = services.BuildServiceProvider();
        Assert.Throws<OptionsValidationException>(
            () => provider.GetRequiredService<IOptions<WebsiteApiOptions>>().Value);
    }

    private sealed class AcceptingAuthenticator : IWebsiteApiRequestAuthenticator
    {
        public ValueTask<bool> AuthenticateAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) => ValueTask.FromResult(true);
    }

    private sealed class ForbiddenHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.Forbidden)
            {
                Content = JsonContent.Create(new { errorCode = "ASQ-WEBSITE-FORBIDDEN" }),
            });
    }

    private sealed class CountingHandler : HttpMessageHandler
    {
        public int CallCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            CallCount++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create("unexpected"),
            });
        }
    }

    private sealed class CapturingHandler : HttpMessageHandler
    {
        public HttpMethod? Method { get; private set; }
        public string? Path { get; private set; }
        public string? Body { get; private set; }
        public Dictionary<string, string> Headers { get; } = new(StringComparer.OrdinalIgnoreCase);

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Method = request.Method;
            Path = request.RequestUri?.PathAndQuery;
            Body = request.Content is null
                ? null
                : await request.Content.ReadAsStringAsync(cancellationToken);
            foreach (var header in request.Headers)
            {
                Headers[header.Key] = string.Join(",", header.Value);
            }

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create("ok"),
            };
        }
    }
}
