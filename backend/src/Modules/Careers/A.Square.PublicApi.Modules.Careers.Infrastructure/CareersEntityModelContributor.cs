using A.Square.PublicApi.Persistence;
using Microsoft.EntityFrameworkCore;

namespace A.Square.PublicApi.Modules.Careers.Infrastructure;

internal sealed class CareersEntityModelContributor : IEntityModelContributor
{
    public void ApplyConfigurations(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(CareersEntityModelContributor).Assembly);
    }
}
