using System.Net;
using System.Net.Http.Json;
using System.Text;
using A.Square.InternalSystem.Chat.Api;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.InternalSystem.FunctionalTests;

/// <summary>D-037 / Phase 2 Block 3: CSRF header, CORS allowlist, forwarded headers, HSTS.</summary>
[Collection(HostCollection.Name)]
public sealed class EdgeHardeningTests(InternalSystemWebApplicationFactory factory)
{
    private const string InternalOrigin = "http://localhost:3002";
    private const string PublicSiteOrigin = "https://www.public-site.test";
    private const string CsrfHeader = "X-Requested-With";
    private const string PeerHeader = "X-Test-Peer";

    private HttpClient CreateClient(bool withCsrfHeader = true)
    {
        var client = factory.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, configuration) =>
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Cors:PublicSiteOrigin"] = PublicSiteOrigin,
                }))).CreateClient();
        if (!withCsrfHeader)
        {
            client.DefaultRequestHeaders.Remove(CsrfHeader);
        }

        return client;
    }

    // ---- CSRF -------------------------------------------------------------------------------------------

    [Theory]
    [InlineData("POST")]
    [InlineData("PUT")]
    [InlineData("PATCH")]
    [InlineData("DELETE")]
    public async Task State_changing_request_without_csrf_header_is_rejected_with_400(string method)
    {
        using var client = CreateClient(withCsrfHeader: false);
        using var request = new HttpRequestMessage(new HttpMethod(method), "/api/v1/vendors/" + Guid.NewGuid())
        {
            Content = JsonContent.Create(new { displayName = "x" }),
        };

        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task State_changing_request_with_wrong_csrf_header_value_is_rejected_with_400()
    {
        using var client = CreateClient(withCsrfHeader: false);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/vendors")
        {
            Content = JsonContent.Create(new { displayName = "x" }),
        };
        request.Headers.Add(CsrfHeader, "XMLHttpRequest");

        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Csrf_rejection_from_a_listed_origin_still_carries_cors_headers()
    {
        using var client = CreateClient(withCsrfHeader: false);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/vendors")
        {
            Content = JsonContent.Create(new { displayName = "x" }),
        };
        request.Headers.Add("Origin", InternalOrigin);

        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(InternalOrigin, Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
    }

    [Fact]
    public async Task Non_json_body_is_rejected_with_415()
    {
        using var client = CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/vendors")
        {
            Content = new StringContent("displayName=x", Encoding.UTF8, "application/x-www-form-urlencoded"),
        };

        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, response.StatusCode);
    }

    [Fact]
    public async Task Multipart_is_rejected_with_415_on_a_non_upload_route()
    {
        using var client = CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/vendors")
        {
            Content = new MultipartFormDataContent { { new StringContent("x"), "displayName" } },
        };

        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, response.StatusCode);
    }

    [Fact]
    public async Task Multipart_passes_the_csrf_check_on_an_upload_route()
    {
        using var client = CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/files")
        {
            Content = new MultipartFormDataContent { { new StringContent("x"), "displayName" } },
        };

        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        // Unauthenticated, so it stops at authentication (401) — proof it got past the CSRF middleware.
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Chat_attachment_raw_upload_of_any_media_type_passes_the_csrf_check_but_needs_the_header()
    {
        var path = $"/api/internal/v1/chat/conversations/{Guid.NewGuid():D}/attachments";
        using var client = CreateClient();
        using var withHeader = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = new ByteArrayContent([1, 2, 3]) { Headers = { ContentType = new("image/png") } },
        };
        using var withoutHeader = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = new ByteArrayContent([1, 2, 3]) { Headers = { ContentType = new("image/png") } },
        };
        withoutHeader.Headers.Add(CsrfHeader, "nope");

        using var okResponse = await client.SendAsync(withHeader, TestContext.Current.CancellationToken);
        using var rejected = await client.SendAsync(withoutHeader, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, okResponse.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
    }

    [Fact]
    public async Task Bodyless_state_changing_request_with_the_header_passes_the_csrf_check()
    {
        using var client = CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/files/" + Guid.NewGuid() + "/archive");

        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Get_does_not_require_the_csrf_header()
    {
        using var client = CreateClient(withCsrfHeader: false);

        using var response = await client.GetAsync("/api/v1/vendors", TestContext.Current.CancellationToken);

        Assert.NotEqual(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.NotEqual(HttpStatusCode.UnsupportedMediaType, response.StatusCode);
    }

    [Fact]
    public async Task Worker_routes_are_exempt_from_the_csrf_check()
    {
        using var client = CreateClient(withCsrfHeader: false);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/internal-api/v1/workers/anything")
        {
            Content = JsonContent.Create(new { }),
        };

        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.NotEqual(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.NotEqual(HttpStatusCode.UnsupportedMediaType, response.StatusCode);
    }

    // ---- CORS -------------------------------------------------------------------------------------------

    [Fact]
    public async Task Request_from_an_unlisted_origin_is_blocked_by_cors()
    {
        using var client = CreateClient();
        using var preflight = Preflight("http://evil.example", "POST", "/api/v1/vendors");
        using var actual = new HttpRequestMessage(HttpMethod.Post, "/api/v1/vendors")
        {
            Content = JsonContent.Create(new { displayName = "x" }),
        };
        actual.Headers.Add("Origin", "http://evil.example");

        using var preflightResponse = await client.SendAsync(preflight, TestContext.Current.CancellationToken);
        using var actualResponse = await client.SendAsync(actual, TestContext.Current.CancellationToken);

        Assert.False(preflightResponse.Headers.Contains("Access-Control-Allow-Origin"));
        Assert.False(actualResponse.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task Listed_origin_with_the_csrf_header_succeeds()
    {
        using var client = CreateClient();
        using var preflight = Preflight(InternalOrigin, "POST", "/api/v1/vendors");
        using var actual = new HttpRequestMessage(HttpMethod.Post, "/api/v1/vendors")
        {
            Content = JsonContent.Create(new { displayName = "x" }),
        };
        actual.Headers.Add("Origin", InternalOrigin);

        using var preflightResponse = await client.SendAsync(preflight, TestContext.Current.CancellationToken);
        using var actualResponse = await client.SendAsync(actual, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NoContent, preflightResponse.StatusCode);
        Assert.Equal(InternalOrigin, Assert.Single(preflightResponse.Headers.GetValues("Access-Control-Allow-Origin")));
        Assert.Equal("true", Assert.Single(preflightResponse.Headers.GetValues("Access-Control-Allow-Credentials")));
        Assert.Equal(InternalOrigin, Assert.Single(actualResponse.Headers.GetValues("Access-Control-Allow-Origin")));
        Assert.Equal("true", Assert.Single(actualResponse.Headers.GetValues("Access-Control-Allow-Credentials")));
        // Past CORS and CSRF; stops at authentication.
        Assert.Equal(HttpStatusCode.Unauthorized, actualResponse.StatusCode);
    }

    [Theory]
    [InlineData("/api/v1/cms/home", true)]
    [InlineData("/api/v1/cms/departments/engineering", true)]
    [InlineData("/api/v1/vendors", false)]
    [InlineData("/api/v1/home", false)]
    [InlineData("/api/v1/cmsx", false)]
    public async Task Public_site_origin_is_allowed_on_cms_routes_only(string path, bool allowed)
    {
        using var client = CreateClient();
        using var request = Preflight(PublicSiteOrigin, "PATCH", path);

        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        if (allowed)
        {
            Assert.Equal(PublicSiteOrigin, Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
            Assert.Equal("true", Assert.Single(response.Headers.GetValues("Access-Control-Allow-Credentials")));
        }
        else
        {
            Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
        }
    }

    [Fact]
    public async Task Internal_origin_is_allowed_on_cms_routes_too()
    {
        using var client = CreateClient();
        using var request = Preflight(InternalOrigin, "PATCH", "/api/v1/cms/home");

        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(InternalOrigin, Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
    }

    [Fact]
    public async Task Public_site_origin_is_not_allowed_when_it_is_not_configured()
    {
        using var client = factory.CreateClient();
        using var request = Preflight(PublicSiteOrigin, "GET", "/api/v1/cms/home");

        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    // ---- Forwarded headers / HSTS ------------------------------------------------------------------------

    [Fact]
    public async Task Cloudflare_headers_from_a_trusted_peer_resolve_client_ip_and_https()
    {
        using var client = CreateProbeClient();
        using var request = ProbeRequest(peer: "10.20.30.40");
        request.Headers.Add("CF-Connecting-IP", "203.0.113.9");
        request.Headers.Add("X-Forwarded-For", "198.51.100.50");
        request.Headers.Add("X-Forwarded-Proto", "https");

        var probe = await SendProbeAsync(client, request);

        Assert.Equal("203.0.113.9", probe.RemoteIp);
        Assert.True(probe.IsHttps);
        Assert.Equal("anonymous:203.0.113.9", probe.RateLimitKey);
    }

    [Fact]
    public async Task Forwarded_headers_from_an_untrusted_peer_are_ignored()
    {
        using var client = CreateProbeClient();
        using var request = ProbeRequest(peer: "198.51.100.7");
        request.Headers.Add("CF-Connecting-IP", "203.0.113.9");
        request.Headers.Add("X-Forwarded-Proto", "https");

        var probe = await SendProbeAsync(client, request);

        Assert.Equal("198.51.100.7", probe.RemoteIp);
        Assert.False(probe.IsHttps);
        Assert.Equal("anonymous:198.51.100.7", probe.RateLimitKey);
    }

    [Fact]
    public async Task Hsts_is_sent_outside_development_once_the_request_is_https()
    {
        using var client = CreateProbeClient();
        using var request = ProbeRequest(peer: "10.20.30.40");
        request.Headers.Add("X-Forwarded-Proto", "https");
        request.Headers.Add("CF-Connecting-IP", "203.0.113.9");

        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        var hsts = Assert.Single(response.Headers.GetValues("Strict-Transport-Security"));
        Assert.Contains("max-age=31536000", hsts);
    }

    [Fact]
    public void Trusted_networks_default_to_render_private_network_and_reject_a_wildcard()
    {
        var environment = new StubEnvironment("Production");
        var defaults = Host.Configuration.EdgeServiceCollectionExtensions.ResolveTrustedNetworks(
            new ConfigurationBuilder().Build(),
            environment);
        Assert.Equal("10.0.0.0/8", Assert.Single(defaults).ToString());

        var wildcard = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Edge:TrustedProxyNetworks:0"] = "0.0.0.0/0" })
            .Build();
        Assert.Throws<InvalidOperationException>(() =>
            Host.Configuration.EdgeServiceCollectionExtensions.ResolveTrustedNetworks(wildcard, environment));
    }

    // ---- helpers ----------------------------------------------------------------------------------------

    private HttpClient CreateProbeClient() =>
        factory.WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
                services.AddSingleton<Microsoft.AspNetCore.Hosting.IStartupFilter, EdgeProbeStartupFilter>()))
            .CreateClient();

    private static HttpRequestMessage ProbeRequest(string peer)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "http://api.example.test/__edge-probe");
        request.Headers.Add(PeerHeader, peer);
        return request;
    }

    private static async Task<EdgeProbe> SendProbeAsync(HttpClient client, HttpRequestMessage request)
    {
        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var probe = await response.Content.ReadFromJsonAsync<EdgeProbe>(TestContext.Current.CancellationToken);
        return Assert.IsType<EdgeProbe>(probe);
    }

    private static HttpRequestMessage Preflight(string origin, string method, string path)
    {
        var request = new HttpRequestMessage(HttpMethod.Options, path);
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", method);
        request.Headers.Add("Access-Control-Request-Headers", "content-type,x-requested-with");
        return request;
    }

    private sealed record EdgeProbe(string? RemoteIp, bool IsHttps, string RateLimitKey);

    private sealed class StubEnvironment(string name) : Microsoft.Extensions.Hosting.IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "test";
        public string ContentRootPath { get; set; } = "/";
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = null!;
    }

    /// <summary>
    /// Simulates the socket peer (TestServer has none) before the Host pipeline, and answers an unmatched
    /// <c>/__edge-probe</c> once it has run, so the assertions see exactly what the pipeline resolved.
    /// </summary>
    private sealed class EdgeProbeStartupFilter : Microsoft.AspNetCore.Hosting.IStartupFilter
    {
        public Action<Microsoft.AspNetCore.Builder.IApplicationBuilder> Configure(
            Action<Microsoft.AspNetCore.Builder.IApplicationBuilder> next) =>
            app =>
            {
                app.Use(async (context, pipeline) =>
                {
                    if (context.Request.Headers.TryGetValue(PeerHeader, out var peer))
                    {
                        context.Connection.RemoteIpAddress = IPAddress.Parse(peer.ToString());
                    }

                    await pipeline();

                    // The Host pipeline has already run (and mutated the connection); an unmatched probe path
                    // ends in an empty 404, which is replaced with what the pipeline resolved.
                    if (context.Request.Path == "/__edge-probe" && !context.Response.HasStarted)
                    {
                        context.Response.StatusCode = StatusCodes.Status200OK;
                        await context.Response.WriteAsJsonAsync(new EdgeProbe(
                            context.Connection.RemoteIpAddress?.ToString(),
                            context.Request.IsHttps,
                            ChatRequestIdentity.ResolveRateLimitActorKey(context)));
                    }
                });
                next(app);
            };
    }
}
