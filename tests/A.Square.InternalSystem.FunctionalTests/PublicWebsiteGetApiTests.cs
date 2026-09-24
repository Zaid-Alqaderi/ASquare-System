using System.Net;
using System.Text.Json;

namespace A.Square.InternalSystem.FunctionalTests;

[Collection(HostCollection.Name)]
public sealed class PublicWebsiteGetApiTests(InternalSystemWebApplicationFactory factory)
{
    [Fact]
    public async Task Public_website_get_routes_are_not_blocked_by_worker_auth_middleware()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await factory.EnsureSchemaMigratedAsync(cancellationToken);
        using var client = factory.CreateClient();

        Assert.Equal(
            HttpStatusCode.OK,
            (await client.GetAsync("/api/v1/submission-settings", cancellationToken)).StatusCode);
        Assert.Equal(
            HttpStatusCode.OK,
            (await client.GetAsync("/api/v1/departments", cancellationToken)).StatusCode);
        Assert.Equal(
            HttpStatusCode.OK,
            (await client.GetAsync("/api/v1/career-opportunities?page=1&pageSize=12", cancellationToken)).StatusCode);

        // Controllers may 404 when published content is absent; middleware must not force 404 for unknown auth.
        var site = await client.GetAsync("/api/v1/site", cancellationToken);
        Assert.True(site.StatusCode is HttpStatusCode.OK or HttpStatusCode.NotFound);

        var home = await client.GetAsync("/api/v1/home", cancellationToken);
        Assert.True(home.StatusCode is HttpStatusCode.OK or HttpStatusCode.NotFound);

        var contact = await client.GetAsync("/api/v1/contact", cancellationToken);
        Assert.True(contact.StatusCode is HttpStatusCode.OK or HttpStatusCode.NotFound);

        var legal = await client.GetAsync("/api/v1/legal-documents/privacy", cancellationToken);
        Assert.True(legal.StatusCode is HttpStatusCode.OK or HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Submission_settings_match_frontend_contract_shape()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await factory.EnsureSchemaMigratedAsync(cancellationToken);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/api/v1/submission-settings", cancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        var root = document.RootElement;
        Assert.True(root.TryGetProperty("privacyPolicyVersion", out var privacy));
        Assert.False(string.IsNullOrWhiteSpace(privacy.GetString()));
        Assert.True(root.TryGetProperty("careerApplications", out var careers));
        Assert.False(careers.GetProperty("enabled").GetBoolean());
        Assert.Equal(10_000_000, careers.GetProperty("maxCvBytes").GetInt64());
        Assert.True(root.TryGetProperty("serviceRequests", out var services));
        Assert.Equal(5, services.GetProperty("maxAttachmentCount").GetInt32());
        Assert.True(root.TryGetProperty("meetingBookings", out var meetings));
        Assert.Equal(160, meetings.GetProperty("nameMax").GetInt32());
    }

    [Fact]
    public async Task Career_opportunities_empty_page_envelope_matches_frontend_shape()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await factory.EnsureSchemaMigratedAsync(cancellationToken);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(
            "/api/v1/career-opportunities?page=1&pageSize=12",
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        var root = document.RootElement;
        Assert.Equal(JsonValueKind.Array, root.GetProperty("items").ValueKind);
        Assert.Equal(1, root.GetProperty("page").GetInt32());
        Assert.Equal(12, root.GetProperty("pageSize").GetInt32());
        Assert.True(root.TryGetProperty("totalCount", out _));
        Assert.True(root.TryGetProperty("totalPages", out _));
    }

    [Fact]
    public async Task Public_website_post_paths_remain_blocked()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var client = factory.CreateClient();

        Assert.Equal(
            HttpStatusCode.NotFound,
            (await client.PostAsync("/api/v1/submission-settings", content: null, cancellationToken)).StatusCode);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await client.PostAsync("/api/v1/career-opportunities", content: null, cancellationToken)).StatusCode);

        // Meeting bookings POST is allowlisted for Express → System acceptance.
        Assert.NotEqual(
            HttpStatusCode.NotFound,
            (await client.PostAsync("/api/v1/meeting-bookings", content: null, cancellationToken)).StatusCode);
        Assert.NotEqual(
            HttpStatusCode.NotFound,
            (await client.PostAsync("/api/v1/service-requests", content: null, cancellationToken)).StatusCode);
    }
}
