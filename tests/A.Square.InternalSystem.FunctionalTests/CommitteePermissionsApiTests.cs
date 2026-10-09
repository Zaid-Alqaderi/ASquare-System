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

/// <summary>D-042 committee management routes and effective committee permissions over HTTP.</summary>
[Collection(HostCollection.Name)]
public sealed class CommitteePermissionsApiTests(InternalSystemWebApplicationFactory factory)
{
    private const string Provider = "test-provider";
    private const string Tenant = "test-tenant";

    [Fact]
    public async Task Employee_without_permission_is_denied_committee_reads_and_writes()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var employee = await SeedEmployeeAsync("Committee Outsider");
        using var client = Client(employee);

        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await client.GetAsync("/api/v1/employment/committees", cancellationToken)).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await client.GetAsync("/api/v1/employment/permissions", cancellationToken)).StatusCode);
        using var create = await SendAsync(
            client,
            HttpMethod.Post,
            "/api/v1/employment/committees",
            new { code = UniqueCode(), displayName = "Nope", permissionCodes = Array.Empty<string>() },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
    }

    [Fact]
    public async Task Member_inherits_committee_permissions_plus_member_grants_until_revoked()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("Committee CEO", roleId: FoundationReferenceData.Roles.CeoId);
        var member = await SeedEmployeeAsync("Committee Member");
        using var ceoClient = Client(ceo);
        using var memberClient = Client(member);

        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await memberClient.GetAsync("/api/v1/employment/employees", cancellationToken)).StatusCode);

        var committee = await CreateCommitteeAsync(
            ceoClient,
            [PermissionCodes.Employees.View, PermissionCodes.Vendors.View],
            cancellationToken);
        var committeeId = committee.GetProperty("id").GetGuid();

        using var add = await SendAsync(
            ceoClient,
            HttpMethod.Post,
            $"/api/v1/employment/committees/{committeeId}/members",
            new { employeeId = member.EmployeeId, reason = "Joins committee" },
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, add.StatusCode);
        using var added = JsonDocument.Parse(await add.Content.ReadAsStringAsync(cancellationToken));
        var membership = Assert.Single(added.RootElement.GetProperty("members").EnumerateArray());
        var membershipId = membership.GetProperty("membershipId").GetGuid();

        using var grants = await SendAsync(
            ceoClient,
            HttpMethod.Put,
            $"/api/v1/employment/committees/{committeeId}/members/{membershipId}/permissions",
            new
            {
                rowVersion = added.RootElement.GetProperty("rowVersion").GetGuid(),
                permissionCodes = new[] { PermissionCodes.Cms.Publish },
            },
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, grants.StatusCode);

        Assert.Equal(
            [PermissionCodes.Cms.Publish, PermissionCodes.Employees.View, PermissionCodes.Vendors.View],
            await MyPermissionsAsync(memberClient, cancellationToken));
        Assert.Equal(
            HttpStatusCode.OK,
            (await memberClient.GetAsync("/api/v1/employment/employees", cancellationToken)).StatusCode);
        Assert.Equal(
            HttpStatusCode.OK,
            (await memberClient.GetAsync($"/api/v1/employment/committees/{committeeId}", cancellationToken)).StatusCode);

        using var memberMutation = await SendAsync(
            memberClient,
            HttpMethod.Post,
            "/api/v1/employment/committees",
            new { code = UniqueCode(), displayName = "Escalation", permissionCodes = Array.Empty<string>() },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Forbidden, memberMutation.StatusCode);

        using var revoke = await SendAsync(
            ceoClient,
            HttpMethod.Post,
            $"/api/v1/employment/committees/{committeeId}/members/{membershipId}/revoke",
            new { reason = "Leaves committee" },
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, revoke.StatusCode);

        Assert.Empty(await MyPermissionsAsync(memberClient, cancellationToken));
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await memberClient.GetAsync("/api/v1/employment/employees", cancellationToken)).StatusCode);

        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        var memberGrant = await database.OrganizationalGroupMembershipPermissionGrants
            .SingleAsync(grant => grant.OrganizationalGroupMembershipId == membershipId, cancellationToken);
        Assert.NotNull(memberGrant.RevokedAt);
        Assert.Equal(ceo.EmployeeId, memberGrant.RevokedByEmployeeId);
    }

    [Fact]
    public async Task Deactivated_committee_grants_nothing_and_stale_row_version_conflicts()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("Committee Lifecycle CEO", roleId: FoundationReferenceData.Roles.CeoId);
        var member = await SeedEmployeeAsync("Committee Lifecycle Member");
        using var ceoClient = Client(ceo);
        using var memberClient = Client(member);

        var committee = await CreateCommitteeAsync(ceoClient, [PermissionCodes.Tasks.ViewAll], cancellationToken);
        var committeeId = committee.GetProperty("id").GetGuid();
        var staleRowVersion = committee.GetProperty("rowVersion").GetGuid();

        using var add = await SendAsync(
            ceoClient,
            HttpMethod.Post,
            $"/api/v1/employment/committees/{committeeId}/members",
            new { employeeId = member.EmployeeId, reason = "Joins" },
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, add.StatusCode);
        using var added = JsonDocument.Parse(await add.Content.ReadAsStringAsync(cancellationToken));
        Assert.Equal([PermissionCodes.Tasks.ViewAll], await MyPermissionsAsync(memberClient, cancellationToken));

        using var rename = await SendAsync(
            ceoClient,
            HttpMethod.Patch,
            $"/api/v1/employment/committees/{committeeId}",
            new { rowVersion = added.RootElement.GetProperty("rowVersion").GetGuid(), displayName = "Renamed" },
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, rename.StatusCode);
        using var renamed = JsonDocument.Parse(await rename.Content.ReadAsStringAsync(cancellationToken));

        using var stale = await SendAsync(
            ceoClient,
            HttpMethod.Put,
            $"/api/v1/employment/committees/{committeeId}/permissions",
            new { rowVersion = staleRowVersion, permissionCodes = Array.Empty<string>() },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);

        using var deactivate = await SendAsync(
            ceoClient,
            HttpMethod.Post,
            $"/api/v1/employment/committees/{committeeId}/deactivate",
            new { rowVersion = renamed.RootElement.GetProperty("rowVersion").GetGuid() },
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, deactivate.StatusCode);
        Assert.Empty(await MyPermissionsAsync(memberClient, cancellationToken));
    }

    [Fact]
    public async Task System_committee_cannot_be_deactivated_and_missing_correlation_is_rejected()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("Committee System CEO", roleId: FoundationReferenceData.Roles.CeoId);
        using var client = Client(ceo);
        var committeeId = FoundationReferenceData.OrganizationalGroups.AdministrationCommitteeId;

        using var detailResponse = await client.GetAsync($"/api/v1/employment/committees/{committeeId}", cancellationToken);
        Assert.Equal(HttpStatusCode.OK, detailResponse.StatusCode);
        using var detail = JsonDocument.Parse(await detailResponse.Content.ReadAsStringAsync(cancellationToken));
        Assert.True(detail.RootElement.GetProperty("isSystem").GetBoolean());

        using var deactivate = await SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/employment/committees/{committeeId}/deactivate",
            new { rowVersion = detail.RootElement.GetProperty("rowVersion").GetGuid() },
            cancellationToken);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, deactivate.StatusCode);

        using var noHeader = await client.PostAsJsonAsync(
            "/api/v1/employment/committees",
            new { code = UniqueCode(), displayName = "No header", permissionCodes = Array.Empty<string>() },
            cancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, noHeader.StatusCode);
    }

    [Fact]
    public async Task Employee_permission_breakdown_separates_committee_and_member_sources()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("Breakdown CEO", roleId: FoundationReferenceData.Roles.CeoId);
        var member = await SeedEmployeeAsync("Breakdown Member");
        var outsider = await SeedEmployeeAsync("Breakdown Outsider");
        using var ceoClient = Client(ceo);
        using var outsiderClient = Client(outsider);
        var url = $"/api/v1/employment/employees/{member.EmployeeId}/permissions";

        Assert.Equal(HttpStatusCode.Forbidden, (await outsiderClient.GetAsync(url, cancellationToken)).StatusCode);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await ceoClient.GetAsync($"/api/v1/employment/employees/{Guid.NewGuid()}/permissions", cancellationToken))
                .StatusCode);

        var empty = await BreakdownAsync(ceoClient, url, cancellationToken);
        Assert.Empty(empty.GetProperty("effectivePermissionCodes").EnumerateArray());
        Assert.Empty(empty.GetProperty("committees").EnumerateArray());

        var viewers = await CreateCommitteeAsync(ceoClient, [PermissionCodes.Employees.View], cancellationToken);
        var viewersId = viewers.GetProperty("id").GetGuid();
        var dormant = await CreateCommitteeAsync(ceoClient, [PermissionCodes.Tasks.ViewAll], cancellationToken);
        var dormantId = dormant.GetProperty("id").GetGuid();

        var viewersMembership = await AddMemberAsync(ceoClient, viewersId, member.EmployeeId, cancellationToken);
        using var grants = await SendAsync(
            ceoClient,
            HttpMethod.Put,
            $"/api/v1/employment/committees/{viewersId}/members/{viewersMembership.MembershipId}/permissions",
            new { rowVersion = viewersMembership.RowVersion, permissionCodes = new[] { PermissionCodes.Cms.Publish } },
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, grants.StatusCode);

        var dormantMembership = await AddMemberAsync(ceoClient, dormantId, member.EmployeeId, cancellationToken);
        using var deactivate = await SendAsync(
            ceoClient,
            HttpMethod.Post,
            $"/api/v1/employment/committees/{dormantId}/deactivate",
            new { rowVersion = dormantMembership.RowVersion },
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, deactivate.StatusCode);

        var breakdown = await BreakdownAsync(ceoClient, url, cancellationToken);
        Assert.Equal(
            [PermissionCodes.Cms.Publish, PermissionCodes.Employees.View],
            Codes(breakdown.GetProperty("effectivePermissionCodes")));
        var committees = breakdown.GetProperty("committees").EnumerateArray().ToArray();
        Assert.Equal(2, committees.Length);
        var active = committees.Single(item => item.GetProperty("committeeId").GetGuid() == viewersId);
        Assert.True(active.GetProperty("isActive").GetBoolean());
        Assert.Equal(viewersMembership.MembershipId, active.GetProperty("membershipId").GetGuid());
        Assert.Equal([PermissionCodes.Employees.View], Codes(active.GetProperty("committeePermissionCodes")));
        Assert.Equal([PermissionCodes.Cms.Publish], Codes(active.GetProperty("memberPermissionCodes")));
        var inactive = committees.Single(item => item.GetProperty("committeeId").GetGuid() == dormantId);
        Assert.False(inactive.GetProperty("isActive").GetBoolean());
        Assert.Equal([PermissionCodes.Tasks.ViewAll], Codes(inactive.GetProperty("committeePermissionCodes")));

        using var memberClient = Client(member);
        var selfView = await BreakdownAsync(memberClient, url, cancellationToken);
        Assert.Equal(2, selfView.GetProperty("committees").GetArrayLength());

        using var revoke = await SendAsync(
            ceoClient,
            HttpMethod.Post,
            $"/api/v1/employment/committees/{viewersId}/members/{viewersMembership.MembershipId}/revoke",
            new { reason = "Leaves" },
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, revoke.StatusCode);

        var afterRevoke = await BreakdownAsync(ceoClient, url, cancellationToken);
        Assert.Empty(afterRevoke.GetProperty("effectivePermissionCodes").EnumerateArray());
        var remaining = Assert.Single(afterRevoke.GetProperty("committees").EnumerateArray());
        Assert.Equal(dormantId, remaining.GetProperty("committeeId").GetGuid());
    }

    private static async Task<JsonElement> BreakdownAsync(
        HttpClient client,
        string url,
        CancellationToken cancellationToken)
    {
        using var response = await client.GetAsync(url, cancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        return document.RootElement.Clone();
    }

    private static string[] Codes(JsonElement array) =>
        array.EnumerateArray().Select(code => code.GetString()!).ToArray();

    private static async Task<(Guid MembershipId, Guid RowVersion)> AddMemberAsync(
        HttpClient client,
        Guid committeeId,
        Guid employeeId,
        CancellationToken cancellationToken)
    {
        using var response = await SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/employment/committees/{committeeId}/members",
            new { employeeId, reason = "Joins" },
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        var membership = document.RootElement.GetProperty("members").EnumerateArray()
            .Single(item => item.GetProperty("employeeId").GetGuid() == employeeId);
        return (membership.GetProperty("membershipId").GetGuid(), document.RootElement.GetProperty("rowVersion").GetGuid());
    }

    private async Task<JsonElement> CreateCommitteeAsync(
        HttpClient client,
        string[] permissionCodes,
        CancellationToken cancellationToken)
    {
        using var response = await SendAsync(
            client,
            HttpMethod.Post,
            "/api/v1/employment/committees",
            new { code = UniqueCode(), displayName = "Functional Committee", permissionCodes },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        Assert.Equal(permissionCodes.Order(StringComparer.Ordinal), document.RootElement.GetProperty("permissionCodes")
            .EnumerateArray()
            .Select(code => code.GetString()!));
        return document.RootElement.Clone();
    }

    private static async Task<string[]> MyPermissionsAsync(HttpClient client, CancellationToken cancellationToken)
    {
        using var response = await client.GetAsync("/api/v1/organization/me/permissions", cancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        return document.RootElement.GetProperty("permissions")
            .EnumerateArray()
            .Select(code => code.GetString()!)
            .ToArray();
    }

    private static string UniqueCode() => $"FT_{Guid.NewGuid():N}"[..30].ToUpperInvariant();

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
