using A.Square.InternalSystem.Persistence.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Website.Cms.Persistence;

public sealed class WebsiteCmsModelConfigurationContributor : IInternalModelConfigurationContributor
{
    public void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(WebsiteCmsModelConfigurationContributor).Assembly);
        WebsitePublicationPointersConfiguration.Configure(modelBuilder);
    }
}
