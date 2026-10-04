using A.Square.InternalSystem.Careers.Domain;
using A.Square.InternalSystem.Persistence.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Careers.Infrastructure.Persistence.Seeding;

/// <summary>
/// Development-only seeder that publishes two open career opportunities for application testing.
/// </summary>
public sealed class CareersDevelopmentSeeder(
    IInternalSystemDbSession dbContext,
    TimeProvider timeProvider)
{
    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        var firstCareerId = CareerOpportunityFactory.DevelopmentSeeds[0].Id;
        if (await dbContext.Set<CareerOpportunity>().AnyAsync(
                opportunity => opportunity.Id == firstCareerId,
                cancellationToken))
        {
            return;
        }

        var now = timeProvider.GetUtcNow();
        foreach (var seed in CareerOpportunityFactory.DevelopmentSeeds)
        {
            dbContext.Set<CareerOpportunity>().Add(CareerOpportunityFactory.CreateOpen(seed, now));
            dbContext.Set<OpportunitySkill>().AddRange(CareerOpportunityFactory.CreateSkills(seed));
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
