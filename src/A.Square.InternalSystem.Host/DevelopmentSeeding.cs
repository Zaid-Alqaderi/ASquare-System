using A.Square.InternalSystem.Careers.Infrastructure.Persistence.Seeding;
using A.Square.InternalSystem.Identity.Infrastructure.Persistence.Seeding;
using A.Square.InternalSystem.Website.Cms.Infrastructure.Persistence.Seeding;
using A.Square.InternalSystem.Website.Submissions.Infrastructure.ServiceManagement.Seeding;

namespace A.Square.InternalSystem.Host;

internal static class DevelopmentSeeding
{
    public static async Task SeedAsync(WebApplication app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        await services.GetRequiredService<IdentityEmployeeSeeder>().SeedAsync();
        await services.GetRequiredService<IdentityDevelopmentAdminSeeder>().SeedAsync();
        await services.GetRequiredService<IdentityDevelopmentRoleAccountsSeeder>().SeedAsync();
        await services.GetRequiredService<IdentityWorkerSeeder>()
            .SeedAsync(DevelopmentWorkerEnvironment.LoadWorkers(app.Environment.ContentRootPath));
        await services.GetRequiredService<IdentityWebsiteBffMachineClientSeeder>().SeedAsync();
        await services.GetRequiredService<WebsitePublishedContentDevelopmentSeeder>().SeedAsync();
        await services.GetRequiredService<WebsiteSettingsDevelopmentSeeder>().SeedAsync();
        await services.GetRequiredService<ServicesDevelopmentSeeder>().SeedAsync();
        await services.GetRequiredService<CareersDevelopmentSeeder>().SeedAsync();
    }
}
