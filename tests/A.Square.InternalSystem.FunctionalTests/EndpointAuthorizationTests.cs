using System.Net;
using System.Net.Http.Json;
using System.Text;
using A.Square.InternalSystem.Identity.Api;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace A.Square.InternalSystem.FunctionalTests;

/// <summary>
/// B-01 regression: /api/v1 reachability is decided by endpoint routing and endpoint authorization metadata, never by a
/// hard-coded path allow-list in middleware.
/// </summary>
[Collection(HostCollection.Name)]
public sealed class EndpointAuthorizationTests(InternalSystemWebApplicationFactory factory)
{
    private const string Provider = "test-provider";
    private const string Tenant = "test-tenant";
    private static readonly string SomeCalendarEntryId = Guid.NewGuid().ToString();

    public static TheoryData<string, string> ModuleRoutes => new()
    {
        { "Calendar", "/api/v1/calendar" },
        { "MeetingDetails", $"/api/v1/calendar/{SomeCalendarEntryId}/details" },
        { "Vendors", "/api/v1/vendors" },
        { "VendorCapabilities", "/api/v1/vendors/capabilities" },
        { "Tasks", "/api/v1/tasks" },
        { "Files", "/api/v1/files" },
        { "Profiles", "/api/v1/profiles" },
        { "EmploymentPortal", "/api/v1/employment/employees" },
    };

    [Theory]
    [MemberData(nameof(ModuleRoutes))]
    public async Task Anonymous_request_to_module_route_is_401_not_404(string module, string url)
    {
        using var client = factory.CreateClient();

        var response = await client.GetAsync(url, TestContext.Current.CancellationToken);

        Assert.True(
            response.StatusCode == HttpStatusCode.Unauthorized,
            $"{module} GET {url} answered {(int)response.StatusCode}, expected 401");
    }

    [Theory]
    [MemberData(nameof(ModuleRoutes))]
    public async Task Authorized_caller_reaches_module_handler(string module, string url)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var subjectId = await SeedCeoAsync(cancellationToken);
        using var client = factory.WithVerifiedIdentity(Provider, Tenant, subjectId).CreateClient();

        // A handler may legitimately answer 404 for a missing parent, so meeting details are probed under a real one.
        if (module == "MeetingDetails")
        {
            url = await CreateCalendarEntryAsync(client, cancellationToken) + "/details";
        }

        var response = await client.GetAsync(url, cancellationToken);

        Assert.True(
            response.StatusCode is not (HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            && (int)response.StatusCode < 500
            && (module == "MeetingDetails" || response.StatusCode != HttpStatusCode.NotFound),
            $"{module} GET {url} answered {(int)response.StatusCode}");
    }

    [Theory]
    [InlineData("/api/v1/does-not-exist")]
    [InlineData("/api/v1/calendar/not-a-guid/nowhere")]
    [InlineData("/api/v1/employment/nowhere")]
    public async Task Unknown_api_v1_route_is_404_for_anonymous_and_authenticated_callers(string url)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var anonymous = factory.CreateClient();
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync(url, cancellationToken)).StatusCode);

        var subjectId = await SeedCeoAsync(cancellationToken);
        using var authenticated = factory.WithVerifiedIdentity(Provider, Tenant, subjectId).CreateClient();
        Assert.Equal(HttpStatusCode.NotFound, (await authenticated.GetAsync(url, cancellationToken)).StatusCode);
    }

    // Statuses captured from the pre-fix build (anonymous caller, empty JSON body where a body is required).
    public static TheoryData<string, string, HttpStatusCode> PublicEndpoints => new()
    {
        { "GET", "/api/v1/site", HttpStatusCode.OK },
        { "GET", "/api/v1/home", HttpStatusCode.OK },
        { "GET", "/api/v1/contact", HttpStatusCode.OK },
        { "GET", "/api/v1/submission-settings", HttpStatusCode.OK },
        { "GET", "/api/v1/departments", HttpStatusCode.OK },
        { "GET", "/api/v1/departments/no-such-department", HttpStatusCode.NotFound },
        { "GET", "/api/v1/career-opportunities", HttpStatusCode.OK },
        { "GET", "/api/v1/career-opportunities/no-such-role", HttpStatusCode.NotFound },
        { "GET", "/api/v1/legal-documents/no-such-kind", HttpStatusCode.NotFound },
        { "POST", "/api/v1/meeting-bookings", HttpStatusCode.BadRequest },
        { "POST", "/api/v1/service-requests", HttpStatusCode.BadRequest },
        { "POST", "/api/v1/career-opportunities/no-such-role/applications", HttpStatusCode.BadRequest },
        { "POST", "/api/v1/session/establish", HttpStatusCode.BadRequest },
        { "POST", "/api/v1/session/logout", HttpStatusCode.NoContent },
        { "POST", "/api/v1/session/refresh", HttpStatusCode.BadRequest },
        { "GET", "/api/v1/me", HttpStatusCode.Unauthorized },
        { "GET", "/health/live", HttpStatusCode.OK },
        { "GET", "/health/ready", HttpStatusCode.OK },
    };

    [Theory]
    [MemberData(nameof(PublicEndpoints))]
    public async Task Previously_public_endpoint_is_still_anonymously_reachable_with_the_same_status(
        string method,
        string url,
        HttpStatusCode expected)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await factory.EnsureWebsiteContentSeedAsync(cancellationToken);
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(new HttpMethod(method), url);
        if (method == "POST")
        {
            request.Content = new StringContent("{}", Encoding.UTF8, "application/json");
        }

        using var response = await client.SendAsync(request, cancellationToken);

        Assert.Equal(expected, response.StatusCode);
    }

    // These controllers act on any employee id the caller supplies and perform no authorization of their own. The old
    // allow-list was the only thing keeping them unreachable; the explicit deny-all policy must keep that true.
    [Theory]
    [InlineData("POST", "/api/v1/sessions/00000000-0000-0000-0000-000000000001")]
    [InlineData("POST", "/api/v1/sessions/refresh")]
    [InlineData("POST", "/api/v1/sessions/employees/00000000-0000-0000-0000-000000000001/revoke-all")]
    [InlineData("POST", "/api/v1/mfa/00000000-0000-0000-0000-000000000001/disable")]
    [InlineData("POST", "/api/v1/passwords/00000000-0000-0000-0000-000000000001/change")]
    public async Task Identity_administration_routes_are_never_reachable_over_api_v1(string method, string url)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var subjectId = await SeedCeoAsync(cancellationToken);
        using var anonymous = factory.CreateClient();
        using var authenticated = factory.WithVerifiedIdentity(Provider, Tenant, subjectId).CreateClient();

        foreach (var client in new[] { anonymous, authenticated })
        {
            using var request = new HttpRequestMessage(new HttpMethod(method), url);
            if (method == "POST")
            {
                request.Content = new StringContent("{}", Encoding.UTF8, "application/json");
            }

            using var response = await client.SendAsync(request, cancellationToken);
            Assert.True(
                response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden,
                $"{method} {url} answered {(int)response.StatusCode}");
        }
    }

    /// <summary>
    /// D-028: Identity no longer has an employee, role or permission model. Its dev-only employee API and its
    /// role/permission endpoints are gone; Organization's Employment Portal is the only employee-management API.
    /// </summary>
    [Theory]
    [InlineData("GET", "/api/v1/employees")]
    [InlineData("POST", "/api/v1/employees")]
    [InlineData("GET", "/api/v1/employees/00000000-0000-0000-0000-000000000001")]
    [InlineData("POST", "/api/v1/employees/00000000-0000-0000-0000-000000000001/suspend")]
    [InlineData("POST", "/api/v1/authorization/employees/00000000-0000-0000-0000-000000000001/roles")]
    [InlineData("GET", "/api/v1/authorization/employees/00000000-0000-0000-0000-000000000001/permissions")]
    public async Task Removed_identity_employee_and_authorization_routes_are_not_mapped(string method, string url)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var subjectId = await SeedCeoAsync(cancellationToken);
        using var authenticated = factory.WithVerifiedIdentity(Provider, Tenant, subjectId).CreateClient();

        using var request = new HttpRequestMessage(new HttpMethod(method), url);
        if (method == "POST")
        {
            request.Content = new StringContent("{}", Encoding.UTF8, "application/json");
        }

        using var response = await authenticated.SendAsync(request, cancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("Development", false)]
    [InlineData("Testing", true)]
    [InlineData("Production", true)]
    public void Development_only_endpoints_answer_404_outside_development(string environmentName, bool expectNotFound)
    {
        var services = new ServiceCollection()
            .AddSingleton<IHostEnvironment>(new StubHostEnvironment(environmentName))
            .BuildServiceProvider();
        var httpContext = new DefaultHttpContext { RequestServices = services };
        var context = new ResourceExecutingContext(
            new ActionContext(httpContext, new RouteData(), new ActionDescriptor()),
            [],
            []);

        new DevelopmentOnlyAttribute().OnResourceExecuting(context);

        Assert.Equal(expectNotFound, context.Result is NotFoundResult);
    }

    private async Task<string> CreateCalendarEntryAsync(HttpClient client, CancellationToken cancellationToken)
    {
        using var create = await client.PostAsync(
            "/api/v1/calendar",
            new StringContent(
                """
                {
                  "entryType":"OnSiteMeeting",
                  "title":"B-01 authorization probe",
                  "isAllDay":false,
                  "locationType":"Unspecified",
                  "startsAt":"2031-10-15T09:00:00Z",
                  "endsAt":"2031-10-15T10:00:00Z",
                  "timeZoneId":"Asia/Riyadh"
                }
                """,
                Encoding.UTF8,
                "application/json"),
            cancellationToken);
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var body = await create.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>(cancellationToken);
        return $"/api/v1/calendar/{body.GetProperty("id").GetGuid()}";
    }

    private async Task<string> SeedCeoAsync(CancellationToken cancellationToken)
    {
        await factory.EnsureSchemaMigratedAsync(cancellationToken);
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        var now = DateTimeOffset.UtcNow;
        var subjectId = Guid.NewGuid().ToString("N");
        var employee = new Employee
        {
            Id = Guid.NewGuid(),
            EmployeeNumber = Guid.NewGuid().ToString("N"),
            Username = $"test-{Guid.NewGuid():N}",
            DisplayName = "B-01 Authorization CEO",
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

        var activeCeoAssignments = await database.EmployeeRoleAssignments
            .Where(item => item.RoleId == FoundationReferenceData.Roles.CeoId && item.EndedAt == null)
            .ToListAsync(cancellationToken);
        activeCeoAssignments.ForEach(item => item.EndedAt = now);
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

    private sealed class StubHostEnvironment(string environmentName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;

        public string ApplicationName { get; set; } = "B01";

        public string ContentRootPath { get; set; } = string.Empty;

        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
