using System.Net;
using A.Square.PublicApi.Modules.Departments.Infrastructure;
using A.Square.PublicApi.Modules.Submissions.Application;

namespace A.Square.PublicApi.IntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class SubmissionIdempotencyHeaderPostgreSqlTests
{
    private readonly PostgreSqlFixture _fixture;

    public SubmissionIdempotencyHeaderPostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Theory]
    [InlineData("a1b2c3d4-e5f6-4789-a012-3456789abcde")]
    [InlineData("A1B2C3D4-E5F6-4789-A012-3456789ABCDE")]
    public async Task Post_accepts_hyphenated_uuid_v4_idempotency_header(string key)
    {
        await using var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(_fixture.ConnectionString);
        using var request = SubmissionTestSupport.CreateServiceRequestMessage(
            Guid.Parse(key),
            SubmissionTestSupport.BaseServiceScalars(DepartmentSeedData.ItSolutionsSlug));
        using var response = await harness.Client.SendAsync(request);
        Assert.NotEqual(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    [InlineData("a1b2c3d4-e5f6-5789-a012-3456789abcde")]
    [InlineData("not-a-uuid")]
    [InlineData("a1b2c3d4-e5f6-4789-a012-3456789abcde ")]
    public async Task Post_rejects_invalid_idempotency_header_before_body(string key)
    {
        await using var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(_fixture.ConnectionString);
        var content = new MultipartFormDataContent();
        content.Add(new StringContent("x"), SubmissionFieldNames.RequesterName);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/service-requests")
        {
            Content = content,
        };
        request.Headers.TryAddWithoutValidation("Idempotency-Key", key);
        request.Headers.TryAddWithoutValidation("X-ASQ-Turnstile-Token", SubmissionTestSupport.TurnstileToken);
        using var response = await harness.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, harness.Trace.Count("BodyRead"));
    }

    [Fact]
    public async Task Missing_idempotency_header_is_rejected()
    {
        await using var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(_fixture.ConnectionString);
        var content = new MultipartFormDataContent();
        content.Add(new StringContent("x"), SubmissionFieldNames.RequesterName);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/service-requests")
        {
            Content = content,
        };
        request.Headers.TryAddWithoutValidation("X-ASQ-Turnstile-Token", SubmissionTestSupport.TurnstileToken);
        using var response = await harness.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
