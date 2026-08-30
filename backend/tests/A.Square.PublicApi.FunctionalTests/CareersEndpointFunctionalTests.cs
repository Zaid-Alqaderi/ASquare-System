using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace A.Square.PublicApi.FunctionalTests;

public sealed class CareersEndpointFunctionalTests : IClassFixture<IsolatedWebApplicationFactory>
{
    private readonly IsolatedWebApplicationFactory _factory;

    public CareersEndpointFunctionalTests(IsolatedWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Theory]
    [InlineData("/api/v1/career-opportunities?department=")]
    [InlineData("/api/v1/career-opportunities?department=%20%20")]
    [InlineData("/api/v1/career-opportunities?department=%20%20%20")]
    [InlineData("/api/v1/career-opportunities?department=REJECTED-FIRST&department=REJECTED-SECOND")]
    [InlineData("/api/v1/career-opportunities?engagementType=")]
    [InlineData("/api/v1/career-opportunities?engagementType=%20")]
    [InlineData("/api/v1/career-opportunities?engagementType=%20%20")]
    [InlineData("/api/v1/career-opportunities?engagementType=freelance")]
    [InlineData("/api/v1/career-opportunities?engagementType=Internship")]
    [InlineData("/api/v1/career-opportunities?engagementType=FULL-TIME")]
    [InlineData("/api/v1/career-opportunities?engagementType=Full-Time")]
    [InlineData("/api/v1/career-opportunities?engagementType=PART-TIME")]
    [InlineData("/api/v1/career-opportunities?engagementType=Contract")]
    [InlineData("/api/v1/career-opportunities?engagementType=internship&engagementType=full-time")]
    [InlineData("/api/v1/career-opportunities?page=")]
    [InlineData("/api/v1/career-opportunities?page=0")]
    [InlineData("/api/v1/career-opportunities?page=-1")]
    [InlineData("/api/v1/career-opportunities?page=-3")]
    [InlineData("/api/v1/career-opportunities?page=%201")]
    [InlineData("/api/v1/career-opportunities?page=%2B1")]
    [InlineData("/api/v1/career-opportunities?page=1.5")]
    [InlineData("/api/v1/career-opportunities?page=1.0")]
    [InlineData("/api/v1/career-opportunities?page=abc")]
    [InlineData("/api/v1/career-opportunities?page=2147483648")]
    [InlineData("/api/v1/career-opportunities?page=99999999999")]
    [InlineData("/api/v1/career-opportunities?page=1&page=2")]
    [InlineData("/api/v1/career-opportunities?pageSize=")]
    [InlineData("/api/v1/career-opportunities?pageSize=0")]
    [InlineData("/api/v1/career-opportunities?pageSize=51")]
    [InlineData("/api/v1/career-opportunities?pageSize=-1")]
    [InlineData("/api/v1/career-opportunities?pageSize=%2B12")]
    [InlineData("/api/v1/career-opportunities?pageSize=12.0")]
    [InlineData("/api/v1/career-opportunities?pageSize=12.5")]
    [InlineData("/api/v1/career-opportunities?pageSize=abc")]
    [InlineData("/api/v1/career-opportunities?pageSize=2147483648")]
    [InlineData("/api/v1/career-opportunities?pageSize=99999999999")]
    [InlineData("/api/v1/career-opportunities?pageSize=12&pageSize=12")]
    public async Task Career_opportunities_endpoint_returns_safe_validation_without_database_roundtrip(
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
        Assert.DoesNotContain("REJECTED-FIRST", GetStringValues(root), StringComparer.Ordinal);
        Assert.DoesNotContain("REJECTED-SECOND", GetStringValues(root), StringComparer.Ordinal);
    }

    [Theory]
    [InlineData("POST")]
    [InlineData("PUT")]
    [InlineData("PATCH")]
    [InlineData("DELETE")]
    public async Task Career_opportunities_endpoint_rejects_mutation_methods(string method)
    {
        using var client = CreateHttpsClient(_factory);
        using var request = new HttpRequestMessage(new HttpMethod(method), "/api/v1/career-opportunities");

        using var response = await client.SendAsync(request);

        Assert.False(response.IsSuccessStatusCode);
        Assert.True(
            response.StatusCode is HttpStatusCode.MethodNotAllowed or HttpStatusCode.NotFound,
            $"Expected 405 or 404 for {method}, got {(int)response.StatusCode}.");
    }

    [Theory]
    [InlineData("POST")]
    [InlineData("PUT")]
    [InlineData("PATCH")]
    [InlineData("DELETE")]
    public async Task Career_opportunity_detail_endpoint_rejects_mutation_methods(string method)
    {
        using var client = CreateHttpsClient(_factory);
        using var request = new HttpRequestMessage(
            new HttpMethod(method),
            "/api/v1/career-opportunities/example-opportunity");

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

    private static List<string> GetStringValues(JsonElement element)
    {
        var values = new List<string>();
        CollectStringValues(element, values);
        return values;
    }

    private static void CollectStringValues(JsonElement element, List<string> values)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.String:
                var value = element.GetString();
                if (!string.IsNullOrEmpty(value))
                {
                    values.Add(value);
                }

                break;
            case JsonValueKind.Object:
                foreach (var property in element.EnumerateObject())
                {
                    CollectStringValues(property.Value, values);
                }

                break;
            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                {
                    CollectStringValues(item, values);
                }

                break;
        }
    }
}
