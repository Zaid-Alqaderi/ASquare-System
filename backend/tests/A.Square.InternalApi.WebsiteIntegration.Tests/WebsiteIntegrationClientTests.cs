using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using A.Square.InternalApi.WebsiteIntegration;
using A.Square.InternalApi.Modules.Submissions.Application;

namespace A.Square.InternalApi.WebsiteIntegration.Tests;

public sealed class WebsiteIntegrationClientTests
{
    [Fact]
    public async Task Public_site_read_uses_the_committed_website_route_without_machine_auth()
    {
        var expected = new WebsiteSiteProfileDto(
            "A Square", "Tagline", "Definition", "Story", null, null, null, [], [], []);
        var handler = JsonHandler(HttpStatusCode.OK, expected);
        var client = new WebsitePublicReadClient(
            CreateTransport(handler, new StubAuthenticator(false)));

        var result = await client.GetSiteAsync();

        Assert.Equal(WebsiteApiOutcome.Success, result.Outcome);
        Assert.Equal("A Square", result.Value!.Name);
        Assert.Equal("/api/v1/site", handler.LastRequestUri);
        Assert.Null(handler.Authorization);
        Assert.Equal(1, handler.CallCount);
    }

    [Fact]
    public async Task Department_and_service_reads_use_slug_filters_and_escape_values()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("[]", Encoding.UTF8, "application/json"),
        });
        var client = new WebsitePublicReadClient(
            CreateTransport(handler, new StubAuthenticator(false)));

        await client.GetDepartmentAsync("it solutions");
        Assert.Equal("/api/v1/departments/it%20solutions", handler.LastRequestUri);
        await client.GetServicesAsync("event-planning");
        Assert.Equal("/api/v1/services?department=event-planning", handler.LastRequestUri);
    }

    [Fact]
    public async Task Career_read_preserves_public_paging_and_filter_contract()
    {
        var expected = new WebsiteCareerOpportunityPageDto([], 2, 20, 0, 0);
        var handler = JsonHandler(HttpStatusCode.OK, expected);
        var client = new WebsitePublicReadClient(
            CreateTransport(handler, new StubAuthenticator(false)));

        var result = await client.GetCareerOpportunitiesAsync(
            2,
            20,
            "marketing",
            "contract");

        Assert.Equal(WebsiteApiOutcome.Success, result.Outcome);
        Assert.Equal(0, result.Value!.TotalCount);
        Assert.Equal(
            "/api/v1/career-opportunities?page=2&pageSize=20&department=marketing&engagementType=contract",
            handler.LastRequestUri);
    }

    [Fact]
    public async Task Website_unavailability_maps_to_stable_error_code()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
        {
            Content = new StringContent(
                "{\"errorCode\":\"ASQ-REMOTE-ERROR\",\"detail\":\"do not expose\"}",
                Encoding.UTF8,
                "application/problem+json"),
        });
        var client = new WebsitePublicReadClient(
            CreateTransport(handler, new StubAuthenticator(false)));

        var result = await client.GetSubmissionSettingsAsync();

        Assert.Equal(WebsiteApiOutcome.Unavailable, result.Outcome);
        Assert.Equal("ASQ-REMOTE-ERROR", result.ErrorCode);
    }

    [Fact]
    public async Task Submission_client_uses_protected_route_filters_and_actor_headers()
    {
        var handler = new StubHandler(request =>
        {
            Assert.Equal(
                "/api/internal-integration/v1/submissions/career-applications?page=2&pageSize=10&departmentId=11111111-1111-1111-1111-111111111111&referenceCode=ASQ-TEST",
                request.RequestUri?.PathAndQuery);
            Assert.Equal("11111111-1111-1111-1111-111111111111", request.Headers.GetValues("X-ASQ-Actor-Object-Id").Single());
            Assert.Equal("33333333-3333-4333-8333-333333333333", request.Headers.GetValues("X-Correlation-ID").Single());
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"items\":[],\"page\":2,\"pageSize\":10,\"totalCount\":0}", Encoding.UTF8, "application/json"),
            };
        });
        var service = new WebsiteSubmissionManagementService(CreateTransport(handler, new StubAuthenticator(true)));
        var actor = new SubmissionActorContext(
            Guid.Parse("22222222-2222-2222-2222-222222222222"),
            Guid.Parse("11111111-1111-1111-1111-111111111111"),
            "Test actor",
            "33333333-3333-4333-8333-333333333333",
            "ChiefExecutiveOfficer",
            [],
            false);

        var result = await service.ListCareerApplicationsAsync(
            new SubmissionListQuery(2, 10, Guid.Parse("11111111-1111-1111-1111-111111111111"), null, "ASQ-TEST"),
            actor,
            CancellationToken.None);

        Assert.Equal(SubmissionOperationError.None, result.Error);
        Assert.Equal(2, result.Value!.Page);
        Assert.Equal("Bearer test-workload-token", handler.Authorization);
    }

    [Fact]
    public async Task Submission_forbidden_problem_details_map_to_stable_forbidden_error()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.Forbidden)
        {
            Content = new StringContent(
                "{\"title\":\"ASQ-SUBMISSIONS-FORBIDDEN\"}",
                Encoding.UTF8,
                "application/problem+json"),
        });
        var service = new WebsiteSubmissionManagementService(CreateTransport(handler, new StubAuthenticator(true)));
        var actor = new SubmissionActorContext(
            Guid.Parse("22222222-2222-2222-2222-222222222222"),
            Guid.Parse("11111111-1111-1111-1111-111111111111"),
            "Test actor",
            "corr",
            "Employee",
            [],
            false);

        var result = await service.ListServiceRequestsAsync(new SubmissionListQuery(), actor, CancellationToken.None);

        Assert.Equal(SubmissionOperationError.Forbidden, result.Error);
        Assert.Equal("ASQ-SUBMISSIONS-FORBIDDEN", result.ErrorCode);
    }

    private static WebsiteApiTransport CreateTransport(
        HttpMessageHandler handler,
        IWebsiteApiRequestAuthenticator authenticator) =>
        new(new HttpClient(handler) { BaseAddress = new Uri("https://website.example") }, authenticator);

    private static StubHandler JsonHandler<T>(HttpStatusCode statusCode, T body) =>
        new(_ => new HttpResponseMessage(statusCode)
        {
            Content = new StringContent(
                JsonSerializer.Serialize(body, new JsonSerializerOptions(JsonSerializerDefaults.Web)),
                Encoding.UTF8,
                "application/json"),
        });

    private sealed class StubAuthenticator(bool succeeds) : IWebsiteApiRequestAuthenticator
    {
        public ValueTask<bool> AuthenticateAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            if (succeeds)
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "test-workload-token");
            }

            return ValueTask.FromResult(succeeds);
        }
    }

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> responseFactory)
        : HttpMessageHandler
    {
        public int CallCount { get; private set; }
        public string? LastRequestUri { get; private set; }
        public string? Authorization { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            CallCount++;
            LastRequestUri = request.RequestUri?.PathAndQuery;
            Authorization = request.Headers.Authorization?.ToString();
            return Task.FromResult(responseFactory(request));
        }
    }
}
