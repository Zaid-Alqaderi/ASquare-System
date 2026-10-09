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

/// <summary>Authorization boundary for the API Ecosystem / Secret Management surface (D-045).</summary>
[Collection(HostCollection.Name)]
public sealed class ApiEcosystemAuthorizationTests(InternalSystemWebApplicationFactory factory)
{
    private const string ListApiKeys = "/api/internal/v1/secrets?category=ApiKey";

    [Fact]
    public async Task Anonymous_callers_are_401()
    {
        using var response = await factory.CreateClient().GetAsync(
            ListApiKeys,
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Active_CEO_can_access_the_API_ecosystem()
    {
        var actor = await SeedActorAsync(RoleCodes.CEO);
        using var client = Client(actor);

        using var response = await client.GetAsync(ListApiKeys, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData(RoleCodes.Administration)]
    [InlineData(RoleCodes.HeadOfDepartment)]
    [InlineData(RoleCodes.Employee)]
    public async Task Active_non_CEO_roles_are_403(string roleCode)
    {
        var actor = await SeedActorAsync(roleCode);
        using var client = Client(actor);

        using var response = await client.GetAsync(ListApiKeys, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Credentials_administrator_permission_does_not_grant_API_ecosystem_access()
    {
        var actor = await SeedActorAsync(RoleCodes.Employee, grantCredentialsAdminister: true);
        using var client = Client(actor);

        using var response = await client.GetAsync(ListApiKeys, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Inactive_CEO_is_403()
    {
        var actor = await SeedActorAsync(RoleCodes.CEO, EmploymentStatus.Deactivated);
        using var client = Client(actor);

        using var response = await client.GetAsync(ListApiKeys, TestContext.Current.CancellationToken);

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
        EmploymentStatus status = EmploymentStatus.Active,
        bool grantCredentialsAdminister = false)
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
            DisplayName = $"API Ecosystem {roleCode}",
            WorkEmail = $"{Guid.NewGuid():N}@example.test",
            EmploymentStatus = status,
            HiredAt = now,
            ActivatedAt = status == EmploymentStatus.Active ? now : null,
            DeactivatedAt = status == EmploymentStatus.Deactivated ? now : null,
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

        if (grantCredentialsAdminister)
        {
            var groupCode = $"API_ECOSYSTEM_TEST_{Guid.NewGuid():N}";
            var group = new OrganizationalGroup
            {
                Id = Guid.NewGuid(),
                Code = groupCode,
                NormalizedCode = groupCode,
                DisplayName = "API Ecosystem authorization test",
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
                    PermissionCode = PermissionCodes.AccountSecurity.Administer,
                    GrantedAt = now,
                    GrantedByEmployeeId = employee.Id,
                });
        }

        await database.SaveChangesAsync(cancellationToken);
        return new SeededActor(issuer.Issue(employee.Id, now));
    }

    private sealed record SeededActor(string AccessToken);
}
