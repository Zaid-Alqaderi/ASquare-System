using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace A.Square.PublicApi.FunctionalTests;

public sealed class ForwardedHeadersTests : IClassFixture<IsolatedWebApplicationFactory>
{
    private readonly IsolatedWebApplicationFactory _factory;

    public ForwardedHeadersTests(IsolatedWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Empty_allowlists_disable_forwarded_header_processing()
    {
        using var factory = _factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(Environments.Production);
            builder.ConfigureLogging(logging => logging.ClearProviders());
        });

        var options = factory.Services
            .GetRequiredService<IOptions<ForwardedHeadersOptions>>()
            .Value;
        Assert.Empty(options.KnownProxies);
        Assert.Empty(options.KnownIPNetworks);

        var context = await SendForwardedHttpsRequest(factory, "10.20.30.40");

        Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
        Assert.Equal("http", context.Request.Scheme);
        Assert.Equal(IPAddress.Parse("10.20.30.40"), context.Connection.RemoteIpAddress);
        Assert.False(context.Response.Headers.ContainsKey("Strict-Transport-Security"));
    }

    [Fact]
    public async Task Active_middleware_ignores_forwarded_headers_from_untrusted_source()
    {
        using var factory = _factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(Environments.Production);
            builder.ConfigureLogging(logging => logging.ClearProviders());
            builder.UseSetting("ForwardedHeaders:KnownProxies:0", "10.20.30.41");
        });

        var options = factory.Services
            .GetRequiredService<IOptions<ForwardedHeadersOptions>>()
            .Value;
        Assert.Contains(IPAddress.Parse("10.20.30.41"), options.KnownProxies);

        var context = await SendForwardedHttpsRequest(factory, "10.20.30.40");

        Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
        Assert.Equal("http", context.Request.Scheme);
        Assert.Equal(IPAddress.Parse("10.20.30.40"), context.Connection.RemoteIpAddress);
        Assert.False(context.Response.Headers.ContainsKey("Strict-Transport-Security"));
    }

    [Fact]
    public async Task Explicitly_configured_proxy_https_header_avoids_redirect_loop()
    {
        using var factory = _factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(Environments.Production);
            builder.ConfigureLogging(logging => logging.ClearProviders());
            builder.UseSetting("ForwardedHeaders:KnownProxies:0", "10.20.30.40");
        });

        var context = await SendForwardedHttpsRequest(factory, "10.20.30.40");

        Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
        Assert.False(context.Response.Headers.ContainsKey("Location"));
        Assert.Equal("https", context.Request.Scheme);
        Assert.Equal(IPAddress.Parse("203.0.113.10"), context.Connection.RemoteIpAddress);
        Assert.True(context.Response.Headers.ContainsKey("Strict-Transport-Security"));
    }

    [Fact]
    public async Task Explicitly_configured_canonical_ipv6_proxy_is_trusted()
    {
        using var factory = _factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(Environments.Production);
            builder.ConfigureLogging(logging => logging.ClearProviders());
            builder.UseSetting("ForwardedHeaders:KnownProxies:0", "2001:db8::40");
        });

        var context = await SendForwardedHttpsRequest(factory, "2001:db8::40");

        Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
        Assert.Equal("https", context.Request.Scheme);
        Assert.Equal(IPAddress.Parse("203.0.113.10"), context.Connection.RemoteIpAddress);
        Assert.True(context.Response.Headers.ContainsKey("Strict-Transport-Security"));
    }

    [Fact]
    public async Task Explicitly_configured_narrow_proxy_network_is_trusted()
    {
        using var factory = _factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(Environments.Production);
            builder.ConfigureLogging(logging => logging.ClearProviders());
            builder.UseSetting("ForwardedHeaders:KnownNetworks:0", "10.20.30.0/24");
        });

        var context = await SendForwardedHttpsRequest(factory, "10.20.30.40");

        Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
        Assert.Equal("https", context.Request.Scheme);
        Assert.True(context.Response.Headers.ContainsKey("Strict-Transport-Security"));
    }

    [Fact]
    public async Task Explicitly_configured_nonoverlapping_ipv6_network_is_trusted()
    {
        using var factory = _factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(Environments.Production);
            builder.ConfigureLogging(logging => logging.ClearProviders());
            builder.UseSetting("ForwardedHeaders:KnownNetworks:0", "2001:db8::/64");
        });

        var context = await SendForwardedHttpsRequest(factory, "2001:db8::40");

        Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
        Assert.Equal("https", context.Request.Scheme);
        Assert.Equal(IPAddress.Parse("203.0.113.10"), context.Connection.RemoteIpAddress);
        Assert.True(context.Response.Headers.ContainsKey("Strict-Transport-Security"));
    }

    [Theory]
    [InlineData("not-an-ip")]
    [InlineData(" 10.20.30.40")]
    [InlineData("010.000.000.001")]
    [InlineData("1.1")]
    [InlineData("0x0A000001")]
    [InlineData("167772161")]
    [InlineData("+10.20.30.40")]
    [InlineData("10.20.30.040")]
    [InlineData("2001:0db8::40")]
    [InlineData("::ffff:10.20.30.40")]
    public async Task Invalid_proxy_configuration_fails_clearly(string configuredProxy)
    {
        using var factory = _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureLogging(logging => logging.ClearProviders());
            builder.UseSetting("ForwardedHeaders:KnownProxies:0", configuredProxy);
        });

        var exception = await Assert.ThrowsAnyAsync<Exception>(async () =>
        {
            using var client = CreateHttpClient(factory);
            using var response = await client.GetAsync("/health/live");
        });

        Assert.Contains(
            "ForwardedHeaders:KnownProxies:0",
            exception.ToString(),
            StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("10.20.0.0/16")]
    [InlineData("10.20.30.1/24")]
    [InlineData("10.20.30.0/not-a-prefix")]
    [InlineData("010.020.030.000/24")]
    [InlineData("1.1/24")]
    [InlineData("0x0A141E00/24")]
    [InlineData("169090560/24")]
    [InlineData("10.020.30.0/24")]
    [InlineData("10.20.30.0/024")]
    [InlineData("10.20.30.0/24 ")]
    [InlineData("2001:0db8::/64")]
    public async Task Unsafe_or_noncanonical_proxy_network_configuration_fails_clearly(
        string configuredNetwork)
    {
        using var factory = _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureLogging(logging => logging.ClearProviders());
            builder.UseSetting("ForwardedHeaders:KnownNetworks:0", configuredNetwork);
        });

        var exception = await Assert.ThrowsAnyAsync<Exception>(async () =>
        {
            using var client = CreateHttpClient(factory);
            using var response = await client.GetAsync("/health/live");
        });

        Assert.Contains(
            "ForwardedHeaders:KnownNetworks:0",
            exception.ToString(),
            StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("::ffff:10.0.0.0/104")]
    [InlineData("::ffff:0.0.0.0/96")]
    [InlineData("::/64")]
    [InlineData("::fffe:0:0/95")]
    public async Task Ipv6_networks_overlapping_mapped_ipv4_space_fail_clearly(
        string configuredNetwork)
    {
        using var factory = _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureLogging(logging => logging.ClearProviders());
            builder.UseSetting("ForwardedHeaders:KnownNetworks:0", configuredNetwork);
        });

        var exception = await Assert.ThrowsAnyAsync<Exception>(async () =>
        {
            using var client = CreateHttpClient(factory);
            using var response = await client.GetAsync("/health/live");
        });

        Assert.Contains(
            "ForwardedHeaders:KnownNetworks:0",
            exception.ToString(),
            StringComparison.Ordinal);
        Assert.Contains(
            "IPv4-mapped IPv6 range",
            exception.ToString(),
            StringComparison.Ordinal);
    }

    private static HttpClient CreateHttpClient(WebApplicationFactory<Program> factory) =>
        factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = false,
                BaseAddress = new Uri("http://api.example.test"),
            });

    private static Task<HttpContext> SendForwardedHttpsRequest(
        WebApplicationFactory<Program> factory,
        string remoteIpAddress)
    {
        return factory.Server.SendAsync(
            context =>
            {
                context.Connection.RemoteIpAddress = IPAddress.Parse(remoteIpAddress);
                context.Request.Method = HttpMethods.Get;
                context.Request.Scheme = "http";
                context.Request.Host = new HostString("api.example.test");
                context.Request.Path = "/health/live";
                context.Request.Headers["X-Forwarded-For"] = "203.0.113.10";
                context.Request.Headers["X-Forwarded-Proto"] = "https";
            },
            CancellationToken.None);
    }
}
