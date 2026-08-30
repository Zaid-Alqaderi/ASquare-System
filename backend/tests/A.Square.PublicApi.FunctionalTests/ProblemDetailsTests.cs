using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace A.Square.PublicApi.FunctionalTests;

public sealed class ProblemDetailsTests : IClassFixture<IsolatedWebApplicationFactory>
{
    private const string ThrowPath = "/_test/throw-unhandled";
    private const string ValidationProbePath = "/_test/validation-problem";
    private const string ExceptionMessage = "test exception message must remain private";
    private const string RejectedSensitiveValue = "REJECTED-SENSITIVE-VALUE";

    private readonly IsolatedWebApplicationFactory _factory;

    public ProblemDetailsTests(IsolatedWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Unhandled_exception_returns_safe_contract_problem_details()
    {
        using var factory = _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureLogging(logging => logging.ClearProviders());
            builder.ConfigureServices(services =>
                services.AddSingleton<IStartupFilter, ThrowingMiddlewareStartupFilter>());
        });
        using var client = CreateHttpsClient(factory);

        using var response = await client.GetAsync(ThrowPath);
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        AssertProblemJson(response.Content.Headers.ContentType);
        AssertNoStore(response.Headers.CacheControl);

        using var document = JsonDocument.Parse(body);
        AssertProblemContract(document.RootElement, "ASQ-UNEXPECTED");
        AssertNoDetail(document.RootElement);
        Assert.False(body.Contains(ExceptionMessage, StringComparison.Ordinal));
        Assert.False(body.Contains(nameof(InvalidOperationException), StringComparison.Ordinal));
        Assert.False(body.Contains(nameof(ThrowingMiddlewareStartupFilter), StringComparison.Ordinal));
        Assert.False(body.Contains(ThrowPath, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Unmatched_route_returns_safe_not_found_problem_details()
    {
        const string unmatchedPath = "/route-that-does-not-exist";
        using var client = CreateHttpsClient(_factory);

        using var response = await client.GetAsync(unmatchedPath);
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        AssertProblemJson(response.Content.Headers.ContentType);
        AssertNoStore(response.Headers.CacheControl);

        using var document = JsonDocument.Parse(body);
        AssertProblemContract(document.RootElement, "ASQ-NOT-FOUND");
        AssertNoDetail(document.RootElement);
        Assert.False(body.Contains(unmatchedPath, StringComparison.Ordinal));
        Assert.False(body.Contains("stack", StringComparison.OrdinalIgnoreCase));
        Assert.False(body.Contains("exception", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Validation_problem_returns_safe_asq_validation_contract_without_echoing_rejected_value()
    {
        using var factory = _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureServices(services =>
            {
                services
                    .AddControllers()
                    .ConfigureApplicationPartManager(manager =>
                    {
                        var alreadyRegistered = manager.ApplicationParts.OfType<AssemblyPart>()
                            .Any(part => part.Assembly == typeof(ValidationProbeController).Assembly);
                        if (!alreadyRegistered)
                        {
                            manager.ApplicationParts.Add(
                                new AssemblyPart(typeof(ValidationProbeController).Assembly));
                        }
                    });
            });
        });
        using var client = CreateHttpsClient(factory);

        using var response = await client.GetAsync(
            $"{ValidationProbePath}?department={RejectedSensitiveValue}");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        AssertProblemJson(response.Content.Headers.ContentType);
        AssertNoStore(response.Headers.CacheControl);

        using var document = JsonDocument.Parse(body);
        var root = document.RootElement;
        AssertProblemContract(root, "ASQ-VALIDATION");

        var departmentErrors = root.GetProperty("errors").GetProperty("department");
        Assert.Equal(JsonValueKind.Array, departmentErrors.ValueKind);
        Assert.NotEmpty(departmentErrors.EnumerateArray());

        var message = departmentErrors[0].GetString();
        Assert.False(string.IsNullOrWhiteSpace(message));
        Assert.Equal(ValidationProbeController.SafeDepartmentValidationMessage, message);

        Assert.False(body.Contains(RejectedSensitiveValue, StringComparison.Ordinal));
        Assert.False(body.Contains("stack", StringComparison.OrdinalIgnoreCase));
        Assert.False(body.Contains("exception", StringComparison.OrdinalIgnoreCase));
    }

    private static HttpClient CreateHttpsClient(WebApplicationFactory<Program> factory)
    {
        return factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
            });
    }

    private static void AssertProblemJson(MediaTypeHeaderValue? contentType)
    {
        Assert.NotNull(contentType);
        Assert.Equal("application/problem+json", contentType.MediaType);
    }

    private static void AssertNoStore(CacheControlHeaderValue? cacheControl)
    {
        Assert.NotNull(cacheControl);
        Assert.True(cacheControl.NoStore);
    }

    private static void AssertProblemContract(JsonElement root, string expectedErrorCode)
    {
        Assert.Equal(expectedErrorCode, root.GetProperty("errorCode").GetString());

        var traceId = root.GetProperty("traceId").GetString();
        Assert.False(string.IsNullOrWhiteSpace(traceId));
    }

    private static void AssertNoDetail(JsonElement root)
    {
        if (root.TryGetProperty("detail", out var detail))
        {
            Assert.True(
                detail.ValueKind is JsonValueKind.Null
                    || (detail.ValueKind is JsonValueKind.String
                        && string.IsNullOrWhiteSpace(detail.GetString())));
        }
    }

    private sealed class ThrowingMiddlewareStartupFilter : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next)
        {
            return app =>
            {
                next(app);
                app.Use((context, nextMiddleware) =>
                {
                    if (context.Request.Path == ThrowPath)
                    {
                        return Task.FromException(new InvalidOperationException(ExceptionMessage));
                    }

                    return nextMiddleware(context);
                });
            };
        }
    }
}

[ApiController]
[Route("_test/validation-problem")]
public sealed class ValidationProbeController : ControllerBase
{
    public const string SafeDepartmentValidationMessage = "The department filter is invalid.";

    [HttpGet]
    public IActionResult Get([FromQuery] string? department)
    {
        _ = department;
        ModelState.AddModelError("department", SafeDepartmentValidationMessage);
        return ValidationProblem(ModelState);
    }
}
