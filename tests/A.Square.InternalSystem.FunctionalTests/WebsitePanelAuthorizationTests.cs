using System.Net;
using System.Net.Http.Headers;
using A.Square.InternalSystem.Domain.Abstractions.Authorization;
using A.Square.InternalSystem.Identity.Application;
using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.InternalSystem.FunctionalTests;

/// <summary>
/// Authorization for Main Website panel endpoints that previously only required a signed-in employee.
/// Aligns with frontend <c>canAccessWebsites</c> / <c>canAccessCms</c>.
/// </summary>
[Collection(HostCollection.Name)]
public sealed class WebsitePanelAuthorizationTests(InternalSystemWebApplicationFactory factory)
{
    private const string ApiClient = "/api/internal/v1/website/api-client";
    private const string CmsAccess = "/api/internal/v1/website/cms-access";
    private const string Settings = "/api/internal/v1/website/settings";

    [Fact]
    public async Task Anonymous_callers_are_401()
    {
        using var client = factory.CreateClient();
        var ct = TestContext.Current.CancellationToken;

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(ApiClient, ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsync(CmsAccess, null, ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(Settings, ct)).StatusCode);
    }

    [Theory]
    [InlineData(RoleCodes.CEO)]
    [InlineData(RoleCodes.Administration)]
    public async Task Panel_roles_can_read_api_client_and_settings(string roleCode)
    {
        var actor = await SeedActorAsync(roleCode);
        using var client = Client(actor);
        var ct = TestContext.Current.CancellationToken;

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(ApiClient, ct)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(Settings, ct)).StatusCode);
    }

    [Theory]
    [InlineData(RoleCodes.HeadOfDepartment)]
    [InlineData(RoleCodes.Employee)]
    public async Task Non_panel_roles_are_403_on_api_client_and_settings(string roleCode)
    {
        var actor = await SeedActorAsync(roleCode);
        using var client = Client(actor);
        var ct = TestContext.Current.CancellationToken;

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(ApiClient, ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsync($"{ApiClient}/rotate", null, ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(Settings, ct)).StatusCode);
    }

    [Fact]
    public async Task Cms_Edit_permission_does_not_open_api_client_or_settings()
    {
        var actor = await SeedActorAsync(RoleCodes.Employee, grantCmsEdit: true);
        using var client = Client(actor);
        var ct = TestContext.Current.CancellationToken;

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(ApiClient, ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(Settings, ct)).StatusCode);
    }

    [Fact]
    public async Task Cms_Edit_permission_can_issue_cms_access()
    {
        var actor = await SeedActorAsync(RoleCodes.Employee, grantCmsEdit: true);
        using var client = Client(actor);

        // Origin unset → authorized but CMS not configured (proves the permission gate passed).
        using var response = await client.PostAsync(CmsAccess, null, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [Fact]
    public async Task Plain_employee_cannot_issue_cms_access()
    {
        var actor = await SeedActorAsync(RoleCodes.Employee);
        using var client = Client(actor);

        using var response = await client.PostAsync(CmsAccess, null, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private HttpClient Client(SeededActor actor)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", actor.AccessToken);
        return client;
    }

    private async Task<SeededActor> SeedActorAsync(
        string roleCode,
        bool grantCmsEdit = false)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await factory.EnsureSchemaMigratedAsync(cancellationToken);
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        var issuer = scope.ServiceProvider.GetRequiredService<IHumanAccessTokenIssuer>();
        var now = DateTimeOffset.UtcNow;
        var employee = new Employee
        {
            Id = Guid.NewGuid(),
            EmployeeNumber = Guid.NewGuid().ToString("N")[..16],
            Username = $"test-{Guid.NewGuid():N}",
            DisplayName = $"Website Panel {roleCode}",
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
            IdentityProvider = HumanAccess.TemporaryProvider,
            SubjectId = employee.Id.ToString("D"),
            LinkedAt = now,
        });

        var roleId = roleCode switch
        {
            RoleCodes.CEO => FoundationReferenceData.Roles.CeoId,
            RoleCodes.Administration => FoundationReferenceData.Roles.AdministrationId,
            RoleCodes.HeadOfDepartment => FoundationReferenceData.Roles.HeadOfDepartmentId,
            _ => FoundationReferenceData.Roles.EmployeeId,
        };
        var scopedDepartmentId = roleCode == RoleCodes.HeadOfDepartment
            ? FoundationReferenceData.Departments.ItSolutionsId
            : (Guid?)null;

        if (roleCode is RoleCodes.CEO or RoleCodes.HeadOfDepartment)
        {
            var currentSeatHolders = await database.EmployeeRoleAssignments
                .Where(assignment => assignment.RoleId == roleId
                    && assignment.ScopeDepartmentId == scopedDepartmentId
                    && assignment.EndedAt == null)
                .ToListAsync(cancellationToken);
            currentSeatHolders.ForEach(assignment => assignment.EndedAt = now);
        }

        database.EmployeeRoleAssignments.Add(new EmployeeRoleAssignment
        {
            Id = Guid.NewGuid(),
            EmployeeId = employee.Id,
            RoleId = roleId,
            ScopeDepartmentId = scopedDepartmentId,
            StartedAt = now,
            AssignedByEmployeeId = employee.Id,
            CreatedAt = now,
        });

        if (roleCode is RoleCodes.HeadOfDepartment or RoleCodes.Employee)
        {
            database.EmployeeDepartmentMemberships.Add(new EmployeeDepartmentMembership
            {
                Id = Guid.NewGuid(),
                EmployeeId = employee.Id,
                DepartmentId = FoundationReferenceData.Departments.ItSolutionsId,
                StartedAt = now,
                AssignedByEmployeeId = employee.Id,
                CreatedAt = now,
            });
        }

        if (grantCmsEdit)
        {
            var groupCode = $"WEBSITE_PANEL_CMS_{Guid.NewGuid():N}";
            var group = new OrganizationalGroup
            {
                Id = Guid.NewGuid(),
                Code = groupCode,
                NormalizedCode = groupCode,
                DisplayName = "Website panel CMS grant",
                IsActive = true,
                CreatedAt = now,
                UpdatedAt = now,
                RowVersion = Guid.NewGuid(),
            };
            var membership = new OrganizationalGroupMembership
            {
                Id = Guid.NewGuid(),
                OrganizationalGroupId = group.Id,
                EmployeeId = employee.Id,
                StartedAt = now,
                AssignedByEmployeeId = employee.Id,
                CreatedAt = now,
            };
            database.OrganizationalGroups.Add(group);
            database.OrganizationalGroupMemberships.Add(membership);
            database.OrganizationalGroupMembershipPermissionGrants.Add(
                new OrganizationalGroupMembershipPermissionGrant
                {
                    Id = Guid.NewGuid(),
                    OrganizationalGroupMembershipId = membership.Id,
                    PermissionCode = PermissionCodes.Cms.Edit,
                    GrantedAt = now,
                    GrantedByEmployeeId = employee.Id,
                });
        }

        await database.SaveChangesAsync(cancellationToken);
        return new SeededActor(employee.Id, issuer.Issue(employee.Id, now));
    }

    private readonly record struct SeededActor(Guid EmployeeId, string AccessToken);
}
