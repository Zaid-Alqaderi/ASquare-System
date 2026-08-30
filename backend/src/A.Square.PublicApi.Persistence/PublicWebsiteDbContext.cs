using Microsoft.EntityFrameworkCore;

namespace A.Square.PublicApi.Persistence;

public sealed class PublicWebsiteDbContext : DbContext
{
    private readonly IEnumerable<IEntityModelContributor> _modelContributors;

    public PublicWebsiteDbContext(
        DbContextOptions<PublicWebsiteDbContext> options,
        IEnumerable<IEntityModelContributor> modelContributors)
        : base(options)
    {
        ArgumentNullException.ThrowIfNull(modelContributors);
        _modelContributors = modelContributors;
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        foreach (var contributor in _modelContributors)
        {
            contributor.ApplyConfigurations(modelBuilder);
        }
    }
}
