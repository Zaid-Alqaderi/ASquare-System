using A.Square.InternalSystem.Persistence.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Careers.Persistence;

public sealed class CareersModelConfigurationContributor : IInternalModelConfigurationContributor
{
    public void Configure(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CareersModelConfigurationContributor).Assembly);
    }
}
