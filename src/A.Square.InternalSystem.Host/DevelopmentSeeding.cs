using A.Square.InternalSystem.Careers.Infrastructure.Persistence.Seeding;
using A.Square.InternalSystem.Chat.Application;
using A.Square.InternalSystem.Identity.Application;
using A.Square.InternalSystem.Identity.Domain.Authorization;
using A.Square.InternalSystem.Identity.Infrastructure.Persistence.Seeding;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence;
using A.Square.InternalSystem.Website.Cms.Infrastructure.Persistence.Seeding;
using A.Square.InternalSystem.Website.Submissions.Infrastructure.ServiceManagement.Seeding;
using Microsoft.EntityFrameworkCore;
using IdentityEmployee = A.Square.InternalSystem.Identity.Domain.Employees.Employee;
using IdentityRole = A.Square.InternalSystem.Identity.Domain.Authorization.Role;
using OrgEmployee = A.Square.InternalSystem.Organization.Domain.Employee;

namespace A.Square.InternalSystem.Host;

internal static class DevelopmentSeeding
{
    private static readonly Guid ChatUsePermissionId = Guid.Parse("41000000-0000-0000-0000-000000000001");
    private static readonly Guid ChatUserRoleId = Guid.Parse("42000000-0000-0000-0000-000000000001");
    private static readonly Guid ChatRolePermissionId = Guid.Parse("43000000-0000-0000-0000-000000000001");
    private static readonly Guid ChatEmployeeRoleId = Guid.Parse("44000000-0000-0000-0000-000000000001");
    private static readonly Guid ChatOrgEmployeeId = IdentityEmployeeSeeder.A2mbyEmployeeId;
    private static readonly Guid ChatIdentityLinkId = Guid.Parse("45000000-0000-0000-0000-000000000001");

    public static async Task SeedAsync(WebApplication app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        await services.GetRequiredService<IdentityEmployeeSeeder>().SeedAsync();
        await services.GetRequiredService<IdentityDevelopmentAdminSeeder>().SeedAsync();
        await services.GetRequiredService<IdentityWorkerSeeder>()
            .SeedAsync(DevelopmentWorkerEnvironment.LoadWorkers(app.Environment.ContentRootPath));
        await services.GetRequiredService<IdentityWebsiteBffMachineClientSeeder>().SeedAsync();
        await services.GetRequiredService<WebsitePublishedContentDevelopmentSeeder>().SeedAsync();
        await services.GetRequiredService<ServicesDevelopmentSeeder>().SeedAsync();
        await services.GetRequiredService<CareersDevelopmentSeeder>().SeedAsync();
        await SeedChatUseAsync(services.GetRequiredService<InternalSystemDbContext>(), services.GetRequiredService<TimeProvider>());
    }

    /// <summary>
    /// Seeds Identity <c>Chat.Use</c> permission + role assignment, and an Org employee
    /// identity-linked to the TemporaryHumanJwt subject (Identity employee id).
    /// </summary>
    private static async Task SeedChatUseAsync(InternalSystemDbContext database, TimeProvider timeProvider)
    {
        var now = timeProvider.GetUtcNow();
        var identityEmployeeExists = await database.Set<IdentityEmployee>()
            .AnyAsync(employee => employee.Id == IdentityEmployeeSeeder.A2mbyEmployeeId);
        if (!identityEmployeeExists)
        {
            return;
        }

        if (!await database.Set<Permission>().AnyAsync(permission => permission.Id == ChatUsePermissionId))
        {
            database.Set<Permission>().Add(new Permission
            {
                Id = ChatUsePermissionId,
                Name = ChatAuthorization.Use,
                NormalizedName = ChatAuthorization.Use.ToUpperInvariant(),
                Description = "Use internal chat",
                CreatedAt = now,
                UpdatedAt = now,
            });
        }

        if (!await database.Set<IdentityRole>().AnyAsync(role => role.Id == ChatUserRoleId))
        {
            database.Set<IdentityRole>().Add(new IdentityRole
            {
                Id = ChatUserRoleId,
                Name = "ChatUser",
                NormalizedName = "CHATUSER",
                Description = "Development chat access",
                CreatedAt = now,
                UpdatedAt = now,
            });
        }

        if (!await database.Set<RolePermission>().AnyAsync(grant => grant.Id == ChatRolePermissionId))
        {
            database.Set<RolePermission>().Add(new RolePermission
            {
                Id = ChatRolePermissionId,
                RoleId = ChatUserRoleId,
                PermissionId = ChatUsePermissionId,
                GrantedAt = now,
            });
        }

        if (!await database.Set<EmployeeRole>().AnyAsync(assignment => assignment.Id == ChatEmployeeRoleId))
        {
            database.Set<EmployeeRole>().Add(new EmployeeRole
            {
                Id = ChatEmployeeRoleId,
                EmployeeId = IdentityEmployeeSeeder.A2mbyEmployeeId,
                RoleId = ChatUserRoleId,
                AssignedAt = now,
            });
        }

        if (!await database.Employees.AnyAsync(employee => employee.Id == ChatOrgEmployeeId))
        {
            database.Employees.Add(new OrgEmployee
            {
                Id = ChatOrgEmployeeId,
                EmployeeNumber = "DEV-A2MBY",
                DisplayName = "A2mby Square",
                WorkEmail = IdentityEmployeeSeeder.A2mbyEmail,
                EmploymentStatus = EmploymentStatus.Active,
                HiredAt = now,
                ActivatedAt = now,
                CreatedAt = now,
                UpdatedAt = now,
            });
        }

        if (!await database.EmployeeIdentityLinks.AnyAsync(link =>
                link.Id == ChatIdentityLinkId
                || (link.UnlinkedAt == null
                    && link.IdentityProvider == HumanAccess.TemporaryProvider
                    && link.TenantId == null
                    && link.SubjectId == IdentityEmployeeSeeder.A2mbyEmployeeId.ToString())))
        {
            database.EmployeeIdentityLinks.Add(new EmployeeIdentityLink
            {
                Id = ChatIdentityLinkId,
                EmployeeId = ChatOrgEmployeeId,
                IdentityProvider = HumanAccess.TemporaryProvider,
                TenantId = null,
                SubjectId = IdentityEmployeeSeeder.A2mbyEmployeeId.ToString(),
                LinkedAt = now,
            });
        }

        await database.SaveChangesAsync();
    }
}
