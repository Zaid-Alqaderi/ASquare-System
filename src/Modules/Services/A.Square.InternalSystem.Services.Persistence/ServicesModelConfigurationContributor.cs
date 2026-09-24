using A.Square.InternalSystem.Persistence.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Services.Persistence;

public sealed class ServicesModelConfigurationContributor : IInternalModelConfigurationContributor
{
    public void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ServicesModelConfigurationContributor).Assembly);
        ServicePublicationPointersConfiguration.Configure(modelBuilder);
    }
}
