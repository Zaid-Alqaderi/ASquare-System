using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;

namespace A.Square.InternalApi.FunctionalTests;

public sealed class InternalHostFunctionalTests : IClassFixture<InternalApiWebApplicationFactory>
{
    private readonly InternalApiWebApplicationFactory _factory;

    public InternalHostFunctionalTests(InternalApiWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Protected_internal_route_requires_authentication_with_problem_details()
    {
        using var response = await _factory.CreateClient().GetAsync("/api/v1/wp1-probe");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        await AssertInternalHeadersAsync(response);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal("authentication_required", ReadExtension(problem, "errorCode"));
        Assert.False(string.IsNullOrWhiteSpace(ReadExtension(problem, "traceId")));
    }

    [Fact]
    public async Task Test_adapter_authenticates_only_when_explicitly_registered_by_test_host()
    {
        using var client = CreateAuthenticatedClient();
        using var response = await client.GetAsync("/api/v1/wp1-probe");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await AssertInternalHeadersAsync(response);
    }

    [Fact]
    public async Task Internal_host_does_not_expose_public_api_controllers()
    {
        using var client = CreateAuthenticatedClient();
        using var response = await client.GetAsync("/api/v1/departments");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        await AssertInternalHeadersAsync(response);
    }

    [Fact]
    public async Task Validation_failure_has_stable_problem_details_and_no_store()
    {
        using var client = CreateAuthenticatedClient();
        using var response = await client.PostAsJsonAsync("/api/v1/wp1-probe/validate", new { name = "" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await AssertInternalHeadersAsync(response);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal("validation_failed", ReadExtension(problem, "errorCode"));
        Assert.Contains("Name", problem.Errors.Keys);
    }

    [Fact]
    public async Task Exception_response_redacts_detail_and_uses_stable_problem_details()
    {
        using var client = CreateAuthenticatedClient();
        using var response = await client.GetAsync("/api/v1/wp1-probe/error");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        await AssertInternalHeadersAsync(response);
        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("Sensitive exception detail sentinel", body, StringComparison.Ordinal);
        var problem = JsonSerializer.Deserialize<ProblemDetails>(body);
        Assert.NotNull(problem);
        Assert.Equal("unexpected_error", ReadExtension(problem, "errorCode"));
    }

    [Theory]
    [InlineData("/health/live")]
    [InlineData("/health/ready")]
    public async Task Health_endpoints_are_probe_accessible_and_no_store(string path)
    {
        using var response = await _factory.CreateClient().GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await AssertInternalHeadersAsync(response);
    }

    [Fact]
    public async Task Development_openapi_is_authenticated()
    {
        using var anonymous = await _factory.CreateClient().GetAsync("/openapi/v1.json");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);

        using var client = CreateAuthenticatedClient();
        using var authenticated = await client.GetAsync("/openapi/v1.json");
        Assert.Equal(HttpStatusCode.OK, authenticated.StatusCode);
        await AssertInternalHeadersAsync(authenticated);
        using var document = JsonDocument.Parse(await authenticated.Content.ReadAsStringAsync());
        var paths = document.RootElement.GetProperty("paths");
        Assert.True(paths.TryGetProperty("/api/v1/wp1-probe", out _));
        Assert.True(paths.TryGetProperty("/api/v1/content/site", out _));
        Assert.True(paths.TryGetProperty("/api/internal/v1/staff", out _));
        Assert.False(paths.TryGetProperty("/api/v1/departments", out _));
        Assert.False(paths.TryGetProperty("/api/v1/service-requests", out _));
    }

    private HttpClient CreateAuthenticatedClient()
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add(TestInternalAuthenticationHandler.IdentityHeader, "wp1-test-actor");
        return client;
    }

    private static Task AssertInternalHeadersAsync(HttpResponseMessage response)
    {
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
        Assert.Equal("no-referrer", response.Headers.GetValues("Referrer-Policy").Single());
        Assert.Contains("camera=()", response.Headers.GetValues("Permissions-Policy").Single(), StringComparison.Ordinal);
        return Task.CompletedTask;
    }

    private static string? ReadExtension(ProblemDetails problem, string name) =>
        problem.Extensions.TryGetValue(name, out var value)
            ? value is JsonElement element ? element.GetString() : value?.ToString()
            : null;
}
