using System.Net;
using A.Square.PublicApi.Modules.Departments.Application;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace A.Square.PublicApi.FunctionalTests;

public sealed class SecurityHeadersTests : IClassFixture<IsolatedWebApplicationFactory>
{
    private const string ExpectedPermissionsPolicy =
        "accelerometer=(), camera=(), geolocation=(), gyroscope=(), magnetometer=(), microphone=(), payment=(), usb=()";

    private readonly IsolatedWebApplicationFactory _factory;

    public SecurityHeadersTests(IsolatedWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Successful_api_response_contains_api_owned_security_headers()
    {
        using var factory = _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IListDepartmentsQuery>();
                services.AddSingleton<IListDepartmentsQuery, SuccessfulDepartmentsQuery>();
            });
        });
        using var client = CreateHttpsClient(factory);

        using var response = await client.GetAsync("/api/v1/departments");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        AssertSecurityHeaders(response);
    }

    [Fact]
    public async Task Problem_details_response_contains_api_owned_security_headers()
    {
        using var client = CreateHttpsClient(_factory);

        using var response = await client.GetAsync("/route-that-does-not-exist");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        AssertSecurityHeaders(response);
    }

    [Fact]
    public async Task Health_response_contains_api_owned_security_headers()
    {
        using var client = CreateHttpsClient(_factory);

        using var response = await client.GetAsync("/health/live");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        AssertSecurityHeaders(response);
    }

    [Fact]
    public async Task Development_openapi_remains_available_with_security_headers()
    {
        using var client = CreateHttpsClient(_factory);

        using var response = await client.GetAsync("/openapi/v1.json");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        AssertSecurityHeaders(response);
    }

    private static HttpClient CreateHttpsClient(WebApplicationFactory<Program> factory) =>
        factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
            });

    private static void AssertSecurityHeaders(HttpResponseMessage response)
    {
        AssertHeader(response, "X-Content-Type-Options", "nosniff");
        AssertHeader(response, "X-Frame-Options", "DENY");
        AssertHeader(response, "Referrer-Policy", "no-referrer");
        AssertHeader(response, "Permissions-Policy", ExpectedPermissionsPolicy);
    }

    private static void AssertHeader(
        HttpResponseMessage response,
        string headerName,
        string expectedValue)
    {
        Assert.True(response.Headers.TryGetValues(headerName, out var values));
        Assert.Equal(expectedValue, Assert.Single(values));
    }

    private sealed class SuccessfulDepartmentsQuery : IListDepartmentsQuery
    {
        public Task<IReadOnlyList<DepartmentListItemDto>> ExecuteAsync(
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            IReadOnlyList<DepartmentListItemDto> result =
            [
                new(
                    "it",
                    "test-department",
                    "Test Department",
                    "Controlled functional-test response.",
                    0),
            ];
            return Task.FromResult(result);
        }
    }
}
