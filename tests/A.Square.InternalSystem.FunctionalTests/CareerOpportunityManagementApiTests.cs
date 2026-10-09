using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using A.Square.InternalSystem.Domain.Abstractions.Authorization;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.InternalSystem.FunctionalTests;

[Collection(HostCollection.Name)]
public sealed class CareerOpportunityManagementApiTests(InternalSystemWebApplicationFactory factory)
{
    [Fact]
    public async Task Matching_head_publishes_for_own_department_but_not_another_department()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await factory.EnsureWebsiteContentSeedAsync(cancellationToken);
        var head = await SeedEmployeeAsync(
            "Marketing Career Head",
            FoundationReferenceData.Departments.MarketingId,
            FoundationReferenceData.Roles.HeadOfDepartmentId,
            cancellationToken);
        var client = Client(head);

        using var capabilities = await client.GetAsync(
            "/api/v1/careers/opportunities/capabilities",
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, capabilities.StatusCode);
        using var capabilityJson = JsonDocument.Parse(
            await capabilities.Content.ReadAsStringAsync(cancellationToken));
        Assert.True(capabilityJson.RootElement.GetProperty("canCreate").GetBoolean());
        Assert.False(capabilityJson.RootElement.GetProperty("canManageAllDepartments").GetBoolean());
        var department = Assert.Single(capabilityJson.RootElement.GetProperty("departments").EnumerateArray());
        Assert.Equal(FoundationReferenceData.Departments.MarketingId, department.GetProperty("id").GetGuid());

        var slug = $"marketing-career-{Guid.NewGuid():N}";
        using var created = await CreateAsync(
            client,
            FoundationReferenceData.Departments.MarketingId,
            slug,
            cancellationToken);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        using var publicDetail = await client.GetAsync(
            $"/api/v1/career-opportunities/{slug}",
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, publicDetail.StatusCode);

        using var denied = await CreateAsync(
            client,
            FoundationReferenceData.Departments.EventsId,
            $"events-career-{Guid.NewGuid():N}",
            cancellationToken);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
    }

    [Fact]
    public async Task Careers_permission_from_committee_publishes_for_any_department()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await factory.EnsureWebsiteContentSeedAsync(cancellationToken);
        var ceo = await SeedEmployeeAsync(
            "Career Permission CEO",
            FoundationReferenceData.Departments.MarketingId,
            FoundationReferenceData.Roles.CeoId,
            cancellationToken);
        var member = await SeedEmployeeAsync(
            "Career Permission Member",
            FoundationReferenceData.Departments.MarketingId,
            roleId: null,
            cancellationToken: cancellationToken);
        var ceoClient = Client(ceo);
        var memberClient = Client(member);

        using var before = await memberClient.GetAsync(
            "/api/v1/careers/opportunities/capabilities",
            cancellationToken);
        using (var beforeJson = JsonDocument.Parse(await before.Content.ReadAsStringAsync(cancellationToken)))
        {
            Assert.False(beforeJson.RootElement.GetProperty("canCreate").GetBoolean());
        }

        using var committee = await SendAsync(
            ceoClient,
            HttpMethod.Post,
            "/api/v1/employment/committees",
            new
            {
                code = $"CAREERS_{Guid.NewGuid():N}"[..30].ToUpperInvariant(),
                displayName = "Careers Committee",
                permissionCodes = new[] { PermissionCodes.Careers.ManageAll },
            },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Created, committee.StatusCode);
        using var committeeJson = JsonDocument.Parse(
            await committee.Content.ReadAsStringAsync(cancellationToken));
        var committeeId = committeeJson.RootElement.GetProperty("id").GetGuid();

        using var add = await SendAsync(
            ceoClient,
            HttpMethod.Post,
            $"/api/v1/employment/committees/{committeeId}/members",
            new { employeeId = member.EmployeeId, reason = "Manage public careers" },
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, add.StatusCode);

        using var capabilities = await memberClient.GetAsync(
            "/api/v1/careers/opportunities/capabilities",
            cancellationToken);
        using var capabilityJson = JsonDocument.Parse(
            await capabilities.Content.ReadAsStringAsync(cancellationToken));
        Assert.True(capabilityJson.RootElement.GetProperty("canCreate").GetBoolean());
        Assert.True(capabilityJson.RootElement.GetProperty("canManageAllDepartments").GetBoolean());
        Assert.Equal(3, capabilityJson.RootElement.GetProperty("departments").GetArrayLength());

        var slug = $"permission-career-{Guid.NewGuid():N}";
        using var created = await CreateAsync(
            memberClient,
            FoundationReferenceData.Departments.ItSolutionsId,
            slug,
            cancellationToken);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        using var publicDetail = await memberClient.GetAsync(
            $"/api/v1/career-opportunities/{slug}",
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, publicDetail.StatusCode);
    }

    [Fact]
    public async Task Global_administration_publishes_for_any_department_by_default()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await factory.EnsureWebsiteContentSeedAsync(cancellationToken);
        var administrator = await SeedEmployeeAsync(
            "Global Careers Administrator",
            FoundationReferenceData.Departments.MarketingId,
            FoundationReferenceData.Roles.AdministrationId,
            cancellationToken);
        using var client = Client(administrator);

        using var capabilities = await client.GetAsync(
            "/api/v1/careers/opportunities/capabilities",
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, capabilities.StatusCode);
        using var capabilityJson = JsonDocument.Parse(
            await capabilities.Content.ReadAsStringAsync(cancellationToken));
        Assert.True(capabilityJson.RootElement.GetProperty("canCreate").GetBoolean());
        Assert.True(capabilityJson.RootElement.GetProperty("canManageAllDepartments").GetBoolean());

        var slug = $"administration-career-{Guid.NewGuid():N}";
        using var created = await CreateAsync(
            client,
            FoundationReferenceData.Departments.EventsId,
            slug,
            cancellationToken);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        using var publicDetail = await client.GetAsync(
            $"/api/v1/career-opportunities/{slug}",
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, publicDetail.StatusCode);
    }

    private static async Task<HttpResponseMessage> CreateAsync(
        HttpClient client,
        Guid departmentId,
        string slug,
        CancellationToken cancellationToken) =>
        await SendAsync(
            client,
            HttpMethod.Post,
            "/api/v1/careers/opportunities",
            new
            {
                departmentId,
                title = "New Public Opportunity",
                slug,
                summary = "A role published by the internal careers management screen.",
                description = "Join A Square and work with the team on meaningful client projects.",
                engagementType = "full-time",
                deadline = DateTimeOffset.UtcNow.AddDays(30),
                displayOrder = 5,
                skills = new[] { "Communication", "Ownership" },
            },
            cancellationToken);

    private static async Task<HttpResponseMessage> SendAsync(
        HttpClient client,
        HttpMethod method,
        string url,
        object body,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, url)
        {
            Content = JsonContent.Create(body),
        };
        request.Headers.Add("X-Correlation-Id", Guid.NewGuid().ToString("D"));
        return await client.SendAsync(request, cancellationToken);
    }

    private HttpClient Client(SeededEmployee employee) =>
        factory.WithVerifiedIdentity("test-provider", "test-tenant", employee.EmployeeId.ToString("D"))
            .CreateClient();

    private async Task<SeededEmployee> SeedEmployeeAsync(
        string displayName,
        Guid departmentId,
        Guid? roleId,
        CancellationToken cancellationToken)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        var now = DateTimeOffset.UtcNow;
        var employee = new Employee
        {
            Id = Guid.NewGuid(),
            EmployeeNumber = Guid.NewGuid().ToString("N"),
            Username = $"test-{Guid.NewGuid():N}",
            DisplayName = displayName,
            WorkEmail = $"{Guid.NewGuid():N}@example.test",
            EmploymentStatus = EmploymentStatus.Active,
            HiredAt = now,
            ActivatedAt = now,
            CreatedAt = now,
            UpdatedAt = now,
            RowVersion = Guid.NewGuid(),
        };
        database.Employees.Add(employee);
        database.EmployeeDepartmentMemberships.Add(new EmployeeDepartmentMembership
        {
            Id = Guid.NewGuid(),
            EmployeeId = employee.Id,
            DepartmentId = departmentId,
            StartedAt = now,
            AssignedByEmployeeId = employee.Id,
            CreatedAt = now,
        });

        if (roleId is Guid role)
        {
            if (role == FoundationReferenceData.Roles.CeoId)
            {
                var activeCeos = await database.EmployeeRoleAssignments
                    .Where(item => item.RoleId == role && item.EndedAt == null)
                    .ToListAsync(cancellationToken);
                activeCeos.ForEach(item => item.EndedAt = now > item.StartedAt ? now : item.StartedAt);
            }

            database.EmployeeRoleAssignments.Add(new EmployeeRoleAssignment
            {
                Id = Guid.NewGuid(),
                EmployeeId = employee.Id,
                RoleId = role,
                ScopeDepartmentId = role == FoundationReferenceData.Roles.HeadOfDepartmentId
                    ? departmentId
                    : null,
                StartedAt = now,
                AssignedByEmployeeId = employee.Id,
                CreatedAt = now,
            });
        }

        await database.SaveChangesAsync(cancellationToken);
        return new SeededEmployee(employee.Id);
    }

    private sealed record SeededEmployee(Guid EmployeeId);
}
