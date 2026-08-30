using System.Net;
using System.Text.Json;
using A.Square.PublicApi.Modules.Submissions.Application;
using Microsoft.AspNetCore.Mvc.Testing;

namespace A.Square.PublicApi.FunctionalTests;

public sealed class SubmissionSettingsFunctionalTests : IClassFixture<IsolatedWebApplicationFactory>
{
    private readonly IsolatedWebApplicationFactory _factory;

    public SubmissionSettingsFunctionalTests(IsolatedWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Submission_settings_returns_disabled_representation_with_no_store()
    {
        using var client = CreateHttpsClient(_factory);
        using var response = await client.GetAsync("/api/v1/submission-settings");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        AssertNoStore(response.Headers.CacheControl);

        using var document = JsonDocument.Parse(body);
        var root = document.RootElement;
        Assert.Equal(PrivacyPolicyVersions.UnpublishedPlaceholder, root.GetProperty("privacyPolicyVersion").GetString());
        Assert.False(root.GetProperty("careerApplications").GetProperty("enabled").GetBoolean());
        Assert.False(root.GetProperty("serviceRequests").GetProperty("enabled").GetBoolean());
        Assert.Equal(SubmissionLimits.MaxCareerCvBytes, root.GetProperty("careerApplications").GetProperty("maxCvBytes").GetInt64());
        Assert.Equal(10_000_000, root.GetProperty("careerApplications").GetProperty("maxCvBytes").GetInt64());
        Assert.Equal(SubmissionLimits.MaxServiceAttachmentCount, root.GetProperty("serviceRequests").GetProperty("maxAttachmentCount").GetInt32());
        Assert.Equal(5, root.GetProperty("serviceRequests").GetProperty("maxAttachmentCount").GetInt32());
        Assert.Equal(20_000_000, root.GetProperty("serviceRequests").GetProperty("maxAttachmentBytes").GetInt64());
        Assert.Equal(50_000_000, root.GetProperty("serviceRequests").GetProperty("maxTotalAttachmentBytes").GetInt64());
        Assert.True(root.GetProperty("careerApplications").GetProperty("exactlyOneCvRequired").GetBoolean());
        Assert.Equal(
            new[] { ".pdf", ".docx" },
            root.GetProperty("careerApplications").GetProperty("allowedCvExtensions").EnumerateArray().Select(item => item.GetString()).ToArray());
        Assert.Contains(
            ".pptx",
            root.GetProperty("serviceRequests").GetProperty("allowedAttachmentExtensions").EnumerateArray().Select(item => item.GetString()));
    }

    [Theory]
    [InlineData("POST", "/api/v1/service-requests")]
    [InlineData("POST", "/api/v1/career-opportunities/test-slug/applications")]
    public async Task Disabled_submission_posts_return_dependency_unavailable_after_headers(
        string method,
        string path)
    {
        using var client = CreateHttpsClient(_factory);
        using var content = new MultipartFormDataContent();
        content.Add(new StringContent("ignored"), "requesterName");
        using var request = new HttpRequestMessage(new HttpMethod(method), path)
        {
            Content = content,
        };
        request.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        request.Headers.TryAddWithoutValidation("X-ASQ-Turnstile-Token", "test-token");

        using var response = await client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        AssertNoStore(response.Headers.CacheControl);
        using var document = JsonDocument.Parse(body);
        Assert.Equal("ASQ-DEPENDENCY-UNAVAILABLE", document.RootElement.GetProperty("errorCode").GetString());
    }

    [Fact]
    public async Task Retired_career_applications_route_remains_not_found()
    {
        using var client = CreateHttpsClient(_factory);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/career-applications");
        using var response = await client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var document = JsonDocument.Parse(body);
        Assert.Equal("ASQ-NOT-FOUND", document.RootElement.GetProperty("errorCode").GetString());
        Assert.False(body.Contains("/api/v1/career-applications", StringComparison.Ordinal));
    }

    private static HttpClient CreateHttpsClient(WebApplicationFactory<Program> factory) =>
        factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
            });

    private static void AssertNoStore(System.Net.Http.Headers.CacheControlHeaderValue? cacheControl)
    {
        Assert.NotNull(cacheControl);
        Assert.True(cacheControl!.NoStore);
    }
}
