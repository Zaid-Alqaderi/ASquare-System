using System.Net;
using System.Net.Http.Json;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.InternalSystem.FunctionalTests;

[Collection(HostCollection.Name)]
public sealed class CorsPolicyTests(InternalSystemWebApplicationFactory factory)
{
    private const string AllowedOrigin = "http://localhost:3002";
    private const string Provider = "test-provider";
    private const string Tenant = "test-tenant";

    [Theory]
    [InlineData("GET")]
    [InlineData("POST")]
    [InlineData("PUT")]
    [InlineData("PATCH")]
    [InlineData("DELETE")]
    public async Task Preflight_allows_each_supported_verb_for_the_internal_frontend_origin(string method)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var client = factory.CreateClient();
        using var request = Preflight(AllowedOrigin, method, "/api/v1/vendors/" + Guid.NewGuid());

        using var response = await client.SendAsync(request, cancellationToken);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(AllowedOrigin, Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
        Assert.Equal("true", Assert.Single(response.Headers.GetValues("Access-Control-Allow-Credentials")));
        var allowedMethods = string.Join(',', response.Headers.GetValues("Access-Control-Allow-Methods"));
        Assert.Contains(method, allowedMethods.Split(',', StringSplitOptions.TrimEntries));
    }

    [Fact]
    public async Task Preflight_advertises_put_and_delete_alongside_existing_verbs()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var client = factory.CreateClient();
        using var request = Preflight(AllowedOrigin, "PUT", "/api/v1/vendors/" + Guid.NewGuid());

        using var response = await client.SendAsync(request, cancellationToken);

        var allowedMethods = string.Join(',', response.Headers.GetValues("Access-Control-Allow-Methods"))
            .Split(',', StringSplitOptions.TrimEntries);
        foreach (var expected in new[] { "GET", "POST", "PUT", "PATCH", "DELETE" })
        {
            Assert.Contains(expected, allowedMethods);
        }
    }

    [Theory]
    [InlineData("http://evil.example")]
    [InlineData("http://localhost:9999")]
    public async Task Preflight_from_an_unlisted_origin_is_not_granted(string origin)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var client = factory.CreateClient();
        using var request = Preflight(origin, "DELETE", "/api/v1/vendors/" + Guid.NewGuid());

        using var response = await client.SendAsync(request, cancellationToken);

        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task Preflight_for_a_verb_outside_the_allow_list_is_not_granted()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var client = factory.CreateClient();
        using var request = Preflight(AllowedOrigin, "TRACE", "/api/v1/vendors/" + Guid.NewGuid());

        using var response = await client.SendAsync(request, cancellationToken);

        var advertised = response.Headers.TryGetValues("Access-Control-Allow-Methods", out var values)
            ? string.Join(',', values).Split(',', StringSplitOptions.TrimEntries)
            : [];
        Assert.DoesNotContain("TRACE", advertised);
    }

    [Fact]
    public async Task Authenticated_put_returns_cors_headers_and_reaches_the_endpoint()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var subjectId = await SeedCeoAsync();
        using var client = factory.WithVerifiedIdentity(Provider, Tenant, subjectId).CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Put, "/api/v1/vendors/" + Guid.NewGuid())
        {
            Content = JsonContent.Create(new { displayName = "Cors Probe" }),
        };
        request.Headers.Add("Origin", AllowedOrigin);

        using var response = await client.SendAsync(request, cancellationToken);

        Assert.Equal(AllowedOrigin, Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
        Assert.NotEqual(HttpStatusCode.MethodNotAllowed, response.StatusCode);
        Assert.NotEqual(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.NotEqual(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Authenticated_delete_returns_cors_headers_and_reaches_the_endpoint()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var subjectId = await SeedCeoAsync();
        using var client = factory.WithVerifiedIdentity(Provider, Tenant, subjectId).CreateClient();
        using var request = new HttpRequestMessage(
            HttpMethod.Delete,
            $"/api/internal/v1/chat/conversations/{Guid.NewGuid()}/messages/{Guid.NewGuid()}?expectedVersion=1");
        request.Headers.Add("Origin", AllowedOrigin);

        using var response = await client.SendAsync(request, cancellationToken);

        Assert.Equal(AllowedOrigin, Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
        Assert.NotEqual(HttpStatusCode.MethodNotAllowed, response.StatusCode);
    }

    [Theory]
    [InlineData("/api/v1/me")]
    [InlineData("/api/v1/cms/home/draft")]
    public async Task Cross_origin_response_exposes_the_activation_email_and_correlation_headers(string path)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Add("Origin", AllowedOrigin);

        using var response = await client.SendAsync(request, cancellationToken);

        Assert.Equal(AllowedOrigin, Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
        var exposed = string.Join(',', response.Headers.GetValues("Access-Control-Expose-Headers"))
            .Split(',', StringSplitOptions.TrimEntries);
        Assert.Contains("X-Activation-Email", exposed);
        Assert.Contains("X-Correlation-Id", exposed);
        // Chat needs both in the browser: Retry-After for the send/upload rate-limit windows, Content-Disposition for names.
        Assert.Contains("Retry-After", exposed);
        Assert.Contains("Content-Disposition", exposed);
    }

    [Fact]
    public async Task Response_from_an_unlisted_origin_exposes_no_headers()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/me");
        request.Headers.Add("Origin", "http://evil.example");

        using var response = await client.SendAsync(request, cancellationToken);

        Assert.False(response.Headers.Contains("Access-Control-Expose-Headers"));
    }

    private static HttpRequestMessage Preflight(string origin, string method, string path)
    {
        var request = new HttpRequestMessage(HttpMethod.Options, path);
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", method);
        request.Headers.Add("Access-Control-Request-Headers", "content-type,authorization");
        return request;
    }

    private async Task<string> SeedCeoAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        var cancellationToken = TestContext.Current.CancellationToken;
        var now = DateTimeOffset.UtcNow;
        var subjectId = Guid.NewGuid().ToString("N");
        var employee = new Employee
        {
            Id = Guid.NewGuid(),
            EmployeeNumber = Guid.NewGuid().ToString("N"),
            Username = $"test-{Guid.NewGuid():N}",
            DisplayName = "Cors Probe CEO",
            WorkEmail = $"{Guid.NewGuid():N}@example.test",
            EmploymentStatus = EmploymentStatus.Active,
            HiredAt = now,
            ActivatedAt = now,
            CreatedAt = now,
            UpdatedAt = now,
        };
        database.Employees.Add(employee);
        database.EmployeeIdentityLinks.Add(new EmployeeIdentityLink
        {
            Id = Guid.NewGuid(),
            EmployeeId = employee.Id,
            IdentityProvider = Provider,
            TenantId = Tenant,
            SubjectId = subjectId,
            LinkedAt = now,
        });

        var activeCeo = await database.EmployeeRoleAssignments
            .Where(item => item.RoleId == FoundationReferenceData.Roles.CeoId && item.EndedAt == null)
            .ToListAsync(cancellationToken);
        activeCeo.ForEach(item => item.EndedAt = now);
        database.EmployeeRoleAssignments.Add(new EmployeeRoleAssignment
        {
            Id = Guid.NewGuid(),
            EmployeeId = employee.Id,
            RoleId = FoundationReferenceData.Roles.CeoId,
            StartedAt = now,
            AssignedByEmployeeId = employee.Id,
            CreatedAt = now,
        });

        await database.SaveChangesAsync(cancellationToken);
        return subjectId;
    }
}
