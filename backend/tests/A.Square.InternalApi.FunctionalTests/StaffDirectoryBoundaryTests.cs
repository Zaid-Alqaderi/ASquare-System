using System.Net;
using System.Text.Json;
using A.Square.InternalApi.Authorization;
using A.Square.InternalApi.Modules.Chat.Application;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace A.Square.InternalApi.FunctionalTests;

public sealed class StaffDirectoryBoundaryTests(InternalApiWebApplicationFactory factory) :
    IClassFixture<InternalApiWebApplicationFactory>
{
    private static readonly Guid TenantId = Guid.Parse("30000000-0000-0000-0000-000000000001");
    private static readonly Guid ObjectId = Guid.Parse("40000000-0000-0000-0000-000000000001");

    [Fact]
    public async Task Staff_search_requires_authentication()
    {
        using var response = await factory.CreateClient().GetAsync("/api/internal/v1/staff");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Staff_search_fails_closed_when_directory_persistence_is_unavailable()
    {
        using var response = await CreateActorClient().GetAsync("/api/internal/v1/staff");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Contains("ASQ-STAFF-DIRECTORY-UNAVAILABLE", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("0", "25")]
    [InlineData("1", "101")]
    [InlineData("2000001", "25")]
    public async Task Staff_search_rejects_unbounded_paging(string page, string pageSize)
    {
        using var response = await CreateActorClient().GetAsync(
            $"/api/internal/v1/staff?page={page}&pageSize={pageSize}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("ASQ-STAFF-DIRECTORY-INVALID-QUERY", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Staff_search_uses_chat_capability_and_fails_closed_for_an_invalid_actor()
    {
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add(TestInternalAuthenticationHandler.IdentityHeader, "malformed-staff-actor");

        using var response = await client.GetAsync("/api/internal/v1/staff");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Staff_search_returns_paged_safe_identity_fields_to_the_frontend()
    {
        var query = new RecordingStaffDirectoryQuery();
        using var configuredFactory = factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IStaffDirectoryQuery>();
                services.AddSingleton<IStaffDirectoryQuery>(query);
            }));
        using var client = configuredFactory.CreateClient();
        AddActorHeaders(client);

        using var response = await client.GetAsync(
            "/api/internal/v1/staff?search=ali&page=2&pageSize=1");
        var json = await response.Content.ReadAsStringAsync();
        var payload = JsonSerializer.Deserialize<StaffDirectoryPageDto>(
            json,
            new JsonSerializerOptions(JsonSerializerDefaults.Web));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(payload);
        Assert.Equal(new StaffDirectorySearchQuery("ali", 2, 1), query.LastQuery);
        Assert.Equal(2, payload.TotalCount);
        Assert.Equal(2, payload.TotalPages);
        Assert.Single(payload.Items);
        Assert.Equal("Alice Example", payload.Items[0].DisplayName);
        Assert.Equal(TenantId, payload.Items[0].TenantId);
        Assert.Equal(ObjectId, payload.Items[0].ObjectId);
        using var document = JsonDocument.Parse(json);
        Assert.Equal(
            ["tenantId", "objectId", "displayName"],
            document.RootElement
                .GetProperty("items")[0]
                .EnumerateObject()
                .Select(property => property.Name)
                .ToArray());
    }

    private HttpClient CreateActorClient() => CreateActorClient(factory);

    private static HttpClient CreateActorClient(InternalApiWebApplicationFactory applicationFactory)
    {
        var client = applicationFactory.CreateClient();
        AddActorHeaders(client);
        return client;
    }

    private static void AddActorHeaders(HttpClient client)
    {
        client.DefaultRequestHeaders.Add(TestInternalAuthenticationHandler.IdentityHeader, "staff-test-actor");
        client.DefaultRequestHeaders.Add(TestInternalAuthenticationHandler.TenantHeader, TenantId.ToString("D"));
        client.DefaultRequestHeaders.Add(TestInternalAuthenticationHandler.ObjectHeader, ObjectId.ToString("D"));
        client.DefaultRequestHeaders.Add(
            TestInternalAuthenticationHandler.BusinessRoleHeader,
            BusinessRole.Employee.ToString());
    }

    private sealed class RecordingStaffDirectoryQuery : IStaffDirectoryQuery
    {
        public StaffDirectorySearchQuery? LastQuery { get; private set; }

        public Task<ChatOperationResult<StaffDirectoryPageDto>> SearchAsync(
            StaffDirectorySearchQuery query,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            LastQuery = query;
            var page = new StaffDirectoryPageDto(
                [new StaffDirectoryUserDto(TenantId, ObjectId, "Alice Example")],
                query.Page,
                query.PageSize,
                2,
                2);
            return Task.FromResult(ChatOperationResult<StaffDirectoryPageDto>.Success(page));
        }
    }
}
