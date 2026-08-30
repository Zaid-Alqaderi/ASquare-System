using A.Square.PublicApi.Modules.Departments.Domain;
using A.Square.PublicApi.Modules.Departments.Infrastructure;
using A.Square.PublicApi.Persistence;
using Microsoft.EntityFrameworkCore;

namespace A.Square.PublicApi.IntegrationTests;

internal static class TestDepartmentData
{
    public static readonly Guid UnpublishedId = DepartmentSeedData.MarketingId;

    // After WP14D, public_route_key allowlist prevents a fourth department. Visibility
    // fixtures unpublish Events so Marketing can remain a published Beta parent.
    public static readonly Guid HiddenParentDepartmentId = DepartmentSeedData.EventCoordinationId;

    public const string UnpublishedSlug = DepartmentSeedData.MarketingSlug;
    public const string UnpublishedName = DepartmentSeedData.MarketingName;

    public static async Task AddUnpublishedAsync(PublicWebsiteDbContext dbContext) =>
        await UnpublishDepartmentAsync(dbContext, UnpublishedId);

    public static async Task UnpublishHiddenParentAsync(PublicWebsiteDbContext dbContext) =>
        await UnpublishDepartmentAsync(dbContext, HiddenParentDepartmentId);

    public static async Task UnpublishDepartmentAsync(PublicWebsiteDbContext dbContext, Guid departmentId)
    {
        var department = await dbContext.Set<Department>()
            .SingleAsync(candidate => candidate.Id == departmentId);
        department.IsPublished = false;
        await dbContext.SaveChangesAsync(CancellationToken.None);
    }

    public static async Task UnpublishServicesAsync(PublicWebsiteDbContext dbContext, Guid departmentId)
    {
        var services = await dbContext.Set<Service>()
            .Where(service => service.DepartmentId == departmentId)
            .ToListAsync(CancellationToken.None);
        foreach (var service in services)
        {
            service.IsPublished = false;
        }

        await dbContext.SaveChangesAsync(CancellationToken.None);
    }
}
