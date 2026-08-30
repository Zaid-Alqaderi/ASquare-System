using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace A.Square.PublicApi.FunctionalTests;

public sealed class PortfolioEndpointFunctionalTests : IClassFixture<IsolatedWebApplicationFactory>
{
    private readonly IsolatedWebApplicationFactory _factory;

    public PortfolioEndpointFunctionalTests(IsolatedWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Theory]
    [InlineData("/api/v1/portfolio?department=")]
    [InlineData("/api/v1/portfolio?department=%20%20")]
    [InlineData("/api/v1/portfolio?department=REJECTED-FIRST&department=REJECTED-SECOND")]
    [InlineData("/api/v1/portfolio?featured=")]
    [InlineData("/api/v1/portfolio?featured=maybe")]
    [InlineData("/api/v1/portfolio?featured=True")]
    [InlineData("/api/v1/portfolio?featured=true&featured=false")]
    [InlineData("/api/v1/portfolio?page=")]
    [InlineData("/api/v1/portfolio?page=0")]
    [InlineData("/api/v1/portfolio?page=-1")]
    [InlineData("/api/v1/portfolio?page=%2B1")]
    [InlineData("/api/v1/portfolio?page=%201")]
    [InlineData("/api/v1/portfolio?page=1.0")]
    [InlineData("/api/v1/portfolio?page=1.5")]
    [InlineData("/api/v1/portfolio?page=abc")]
    [InlineData("/api/v1/portfolio?page=2147483648")]
    [InlineData("/api/v1/portfolio?page=99999999999")]
    [InlineData("/api/v1/portfolio?page=1&page=2")]
    [InlineData("/api/v1/portfolio?pageSize=")]
    [InlineData("/api/v1/portfolio?page=-3")]
    [InlineData("/api/v1/portfolio?pageSize=0")]
    [InlineData("/api/v1/portfolio?pageSize=-1")]
    [InlineData("/api/v1/portfolio?pageSize=%2B12")]
    [InlineData("/api/v1/portfolio?pageSize=%2012")]
    [InlineData("/api/v1/portfolio?pageSize=12.0")]
    [InlineData("/api/v1/portfolio?pageSize=12.5")]
    [InlineData("/api/v1/portfolio?pageSize=abc")]
    [InlineData("/api/v1/portfolio?pageSize=51")]
    [InlineData("/api/v1/portfolio?pageSize=2147483648")]
    [InlineData("/api/v1/portfolio?pageSize=99999999999")]
    [InlineData("/api/v1/portfolio?pageSize=12&pageSize=12")]
    public async Task Portfolio_endpoint_returns_safe_validation_without_database_roundtrip(
        string requestPath)
    {
        using var client = CreateHttpsClient(_factory);

        using var response = await client.GetAsync(requestPath);
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        AssertNoStore(response.Headers.CacheControl);

        using var document = JsonDocument.Parse(body);
        var root = document.RootElement;
        Assert.Equal("ASQ-VALIDATION", root.GetProperty("errorCode").GetString());
        Assert.False(string.IsNullOrWhiteSpace(root.GetProperty("traceId").GetString()));
        Assert.Equal(JsonValueKind.Object, root.GetProperty("errors").ValueKind);
        Assert.False(body.Contains("stack", StringComparison.OrdinalIgnoreCase));
        Assert.False(body.Contains("exception", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain("REJECTED-FIRST", body, StringComparison.Ordinal);
        Assert.DoesNotContain("REJECTED-SECOND", body, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("POST")]
    [InlineData("PUT")]
    [InlineData("PATCH")]
    [InlineData("DELETE")]
    public async Task Portfolio_endpoint_rejects_mutation_methods(string method)
    {
        using var client = CreateHttpsClient(_factory);
        using var request = new HttpRequestMessage(
            new HttpMethod(method),
            "/api/v1/portfolio");

        using var response = await client.SendAsync(request);

        Assert.False(response.IsSuccessStatusCode);
        Assert.True(
            response.StatusCode is HttpStatusCode.MethodNotAllowed or HttpStatusCode.NotFound,
            $"Expected 405 or 404 for {method}, got {(int)response.StatusCode}.");
    }

    private static HttpClient CreateHttpsClient(IsolatedWebApplicationFactory factory)
    {
        var client = factory.CreateClient(
            new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = false,
                BaseAddress = new Uri("https://localhost"),
            });
        return client;
    }

    private static void AssertNoStore(CacheControlHeaderValue? cacheControl)
    {
        Assert.NotNull(cacheControl);
        Assert.True(cacheControl.NoStore);
        Assert.False(cacheControl.Public);
    }
}
