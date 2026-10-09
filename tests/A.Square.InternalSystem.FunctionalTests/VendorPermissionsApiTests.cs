using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using A.Square.InternalSystem.Domain.Abstractions.Authorization;
using A.Square.InternalSystem.Identity.Domain.Credentials;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.InternalSystem.FunctionalTests;

/// <summary>D-042 vendor permissions granted through a real committee: View lists, Open reads detail, Edit manages.</summary>
[Collection(HostCollection.Name)]
public sealed class VendorPermissionsApiTests(InternalSystemWebApplicationFactory factory)
{
    private const string Provider = "test-provider";
    private const string Tenant = "test-tenant";

    [Fact]
    public async Task View_only_lists_summaries_but_cannot_open_or_manage()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var (ceoClient, memberClient) = await SeedGrantedMemberAsync(PermissionCodes.Vendors.View, cancellationToken);
        var vendorId = await CreateVendorAsync(ceoClient, cancellationToken);

        await AssertCapabilitiesAsync(memberClient, canView: true, canOpen: false, canManage: false, cancellationToken);

        using var list = await memberClient.GetAsync("/api/v1/vendors?pageSize=100", cancellationToken);
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        using var document = JsonDocument.Parse(await list.Content.ReadAsStringAsync(cancellationToken));
        var item = document.RootElement.GetProperty("items").EnumerateArray()
            .Single(element => element.GetProperty("id").GetGuid() == vendorId);
        Assert.False(item.TryGetProperty("contacts", out _));
        Assert.False(item.TryGetProperty("internalNotes", out _));

        Assert.Equal(
            HttpStatusCode.NotFound,
            (await memberClient.GetAsync($"/api/v1/vendors/{vendorId}", cancellationToken)).StatusCode);
        using var create = await memberClient.PostAsJsonAsync(
            "/api/v1/vendors",
            new { displayName = "View Only Create", category = "Denied" },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
    }

    [Fact]
    public async Task Open_reads_detail_but_cannot_manage()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var (ceoClient, memberClient) = await SeedGrantedMemberAsync(PermissionCodes.Vendors.Open, cancellationToken);
        var vendorId = await CreateVendorAsync(ceoClient, cancellationToken);

        await AssertCapabilitiesAsync(memberClient, canView: true, canOpen: true, canManage: false, cancellationToken);

        using var detail = await memberClient.GetAsync($"/api/v1/vendors/{vendorId}", cancellationToken);
        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
        using var document = JsonDocument.Parse(await detail.Content.ReadAsStringAsync(cancellationToken));
        Assert.Single(document.RootElement.GetProperty("contacts").EnumerateArray());
        var rowVersion = document.RootElement.GetProperty("rowVersion").GetGuid();

        using var archive = await memberClient.PostAsJsonAsync(
            $"/api/v1/vendors/{vendorId}/archive",
            new { rowVersion },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Forbidden, archive.StatusCode);
    }

    [Fact]
    public async Task Edit_creates_updates_archives_and_restores()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var (_, memberClient) = await SeedGrantedMemberAsync(PermissionCodes.Vendors.Edit, cancellationToken);

        await AssertCapabilitiesAsync(memberClient, canView: true, canOpen: true, canManage: true, cancellationToken);

        var vendorId = await CreateVendorAsync(memberClient, cancellationToken);
        var rowVersion = await ReadRowVersionAsync(memberClient, vendorId, cancellationToken);

        using var update = await memberClient.PutAsJsonAsync(
            $"/api/v1/vendors/{vendorId}",
            new
            {
                rowVersion,
                displayName = "Edited By Permission",
                category = "Production",
                description = (string?)null,
                address = (string?)null,
                internalNotes = (string?)null,
                status = "Active",
                contacts = Array.Empty<object>(),
                serviceOfferings = Array.Empty<object>(),
                links = Array.Empty<object>(),
            },
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        rowVersion = await ReadRowVersionAsync(memberClient, vendorId, cancellationToken);

        using var archive = await memberClient.PostAsJsonAsync(
            $"/api/v1/vendors/{vendorId}/archive",
            new { rowVersion },
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, archive.StatusCode);
        rowVersion = await ReadRowVersionAsync(memberClient, vendorId, cancellationToken);

        using var restore = await memberClient.PostAsJsonAsync(
            $"/api/v1/vendors/{vendorId}/restore",
            new { rowVersion },
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, restore.StatusCode);
    }

    private async Task<(HttpClient Ceo, HttpClient Member)> SeedGrantedMemberAsync(
        string permissionCode,
        CancellationToken cancellationToken)
    {
        var ceo = await SeedEmployeeAsync("Vendor Permission CEO", FoundationReferenceData.Roles.CeoId);
        var member = await SeedEmployeeAsync("Vendor Permission Member");
        var ceoClient = Client(ceo);
        var memberClient = Client(member);

        await AssertCapabilitiesAsync(memberClient, canView: false, canOpen: false, canManage: false, cancellationToken);

        using var create = await SendAsync(
            ceoClient,
            HttpMethod.Post,
            "/api/v1/employment/committees",
            new
            {
                code = $"FT_{Guid.NewGuid():N}"[..30].ToUpperInvariant(),
                displayName = "Vendor Committee",
                permissionCodes = new[] { permissionCode },
            },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        using var created = JsonDocument.Parse(await create.Content.ReadAsStringAsync(cancellationToken));
        var committeeId = created.RootElement.GetProperty("id").GetGuid();

        using var add = await SendAsync(
            ceoClient,
            HttpMethod.Post,
            $"/api/v1/employment/committees/{committeeId}/members",
            new { employeeId = member.EmployeeId, reason = "Vendor access" },
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, add.StatusCode);
        return (ceoClient, memberClient);
    }

    private static async Task AssertCapabilitiesAsync(
        HttpClient client,
        bool canView,
        bool canOpen,
        bool canManage,
        CancellationToken cancellationToken)
    {
        using var response = await client.GetAsync("/api/v1/vendors/capabilities", cancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        Assert.Equal(canView, document.RootElement.GetProperty("canView").GetBoolean());
        Assert.Equal(canOpen, document.RootElement.GetProperty("canOpen").GetBoolean());
        Assert.Equal(canManage, document.RootElement.GetProperty("canManage").GetBoolean());
    }

    private static async Task<Guid> CreateVendorAsync(HttpClient client, CancellationToken cancellationToken)
    {
        using var response = await client.PostAsJsonAsync(
            "/api/v1/vendors",
            new
            {
                displayName = $"Permission Vendor {Guid.NewGuid():N}",
                category = "Production",
                internalNotes = "Sensitive notes",
                status = "Active",
                contacts = new[]
                {
                    new
                    {
                        fullName = "Private Contact",
                        jobTitle = "Manager",
                        email = "contact@example.test",
                        phoneNumber = "+966500000000",
                        isPrimary = true,
                    },
                },
                serviceOfferings = Array.Empty<object>(),
                links = Array.Empty<object>(),
            },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        return document.RootElement.GetProperty("id").GetGuid();
    }

    private static async Task<Guid> ReadRowVersionAsync(HttpClient client, Guid vendorId, CancellationToken cancellationToken)
    {
        using var response = await client.GetAsync($"/api/v1/vendors/{vendorId}", cancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        return document.RootElement.GetProperty("rowVersion").GetGuid();
    }

    private HttpClient Client(SeededEmployee employee) =>
        factory.WithVerifiedIdentity(Provider, Tenant, employee.SubjectId).CreateClient();

    private static async Task<HttpResponseMessage> SendAsync(
        HttpClient client,
        HttpMethod method,
        string url,
        object body,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, url) { Content = JsonContent.Create(body) };
        request.Headers.Add("X-Correlation-Id", Guid.NewGuid().ToString("D"));
        return await client.SendAsync(request, cancellationToken);
    }

    private async Task<SeededEmployee> SeedEmployeeAsync(string displayName, Guid? roleId = null)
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
        database.EmployeeIdentityLinks.Add(new EmployeeIdentityLink
        {
            Id = Guid.NewGuid(),
            EmployeeId = employee.Id,
            IdentityProvider = Provider,
            TenantId = Tenant,
            SubjectId = subjectId,
            LinkedAt = now,
        });
        database.Set<EmployeeCredential>().Add(new EmployeeCredential
        {
            Id = Guid.NewGuid(),
            EmployeeId = employee.Id,
            PasswordHash = "test-password-hash",
            AuthenticationVersion = 1,
            CreatedAt = now,
            UpdatedAt = now,
        });
        database.EmployeeDepartmentMemberships.Add(new EmployeeDepartmentMembership
        {
            Id = Guid.NewGuid(),
            EmployeeId = employee.Id,
            DepartmentId = FoundationReferenceData.Departments.MarketingId,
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
                StartedAt = now,
                AssignedByEmployeeId = employee.Id,
                CreatedAt = now,
            });
        }

        await database.SaveChangesAsync(cancellationToken);
        return new SeededEmployee(employee.Id, subjectId);
    }

    private sealed record SeededEmployee(Guid EmployeeId, string SubjectId);
}
