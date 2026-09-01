using System.Net;
using System.Net.Http.Json;
using A.Square.InternalApi.Authorization;

namespace A.Square.InternalApi.FunctionalTests;

public sealed class Wp3ContentAuthorizationTests(InternalApiWebApplicationFactory factory) :
    IClassFixture<InternalApiWebApplicationFactory>
{
    private static readonly Guid TenantId = Guid.Parse("30000000-0000-0000-0000-000000000001");
    private static readonly Guid ObjectId = Guid.Parse("40000000-0000-0000-0000-000000000001");

    [Theory]
    [InlineData(BusinessRole.Employee, HttpStatusCode.Forbidden)]
    [InlineData(BusinessRole.Head, HttpStatusCode.Forbidden)]
    [InlineData(BusinessRole.GlobalAdministrator, HttpStatusCode.OK)]
    [InlineData(BusinessRole.ChiefExecutiveOfficer, HttpStatusCode.OK)]
    public async Task Site_read_enforces_content_role_matrix(
        BusinessRole role,
        HttpStatusCode expected)
    {
        using var client = CreateActorClient(role);

        using var response = await client.GetAsync("/api/v1/content/site");

        Assert.Equal(expected, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
    }

    [Theory]
    [InlineData(BusinessRole.Employee, HttpStatusCode.Forbidden)]
    [InlineData(BusinessRole.Head, HttpStatusCode.Forbidden)]
    [InlineData(BusinessRole.GlobalAdministrator, HttpStatusCode.OK)]
    [InlineData(BusinessRole.ChiefExecutiveOfficer, HttpStatusCode.OK)]
    public async Task Site_mutation_enforces_content_role_matrix(
        BusinessRole role,
        HttpStatusCode expected)
    {
        using var client = CreateActorClient(role);

        using var response = await client.PostAsJsonAsync(
            "/api/v1/content/site/unpublish",
            new { expectedVersion = 0 });

        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task Content_routes_require_authentication()
    {
        using var response = await factory.CreateClient().GetAsync("/api/v1/content/site");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Unknown_json_members_are_rejected_as_overposting()
    {
        using var client = CreateActorClient(BusinessRole.GlobalAdministrator);

        using var response = await client.PostAsJsonAsync(
            "/api/v1/content/site/unpublish",
            new { expectedVersion = 0, actorObjectId = ObjectId });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Null_draft_content_is_validation_failure_not_authorization_failure()
    {
        using var client = CreateActorClient(BusinessRole.GlobalAdministrator);
        using var content = JsonContent.Create(new { expectedVersion = 0, content = (object?)null });

        using var response = await client.PostAsync("/api/v1/content/site/drafts", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("Departments")]
    [InlineData("services")]
    [InlineData("departments%20")]
    [InlineData("../../company_profile")]
    public async Task Catalog_type_is_an_exact_allowlist(string catalogType)
    {
        using var client = CreateActorClient(BusinessRole.GlobalAdministrator);

        using var response = await client.GetAsync($"/api/v1/content/catalogs/{catalogType}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private HttpClient CreateActorClient(BusinessRole role)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add(TestInternalAuthenticationHandler.IdentityHeader, role.ToString());
        client.DefaultRequestHeaders.Add(TestInternalAuthenticationHandler.TenantHeader, TenantId.ToString());
        client.DefaultRequestHeaders.Add(TestInternalAuthenticationHandler.ObjectHeader, ObjectId.ToString());
        client.DefaultRequestHeaders.Add(TestInternalAuthenticationHandler.BusinessRoleHeader, role.ToString());
        return client;
    }
}
