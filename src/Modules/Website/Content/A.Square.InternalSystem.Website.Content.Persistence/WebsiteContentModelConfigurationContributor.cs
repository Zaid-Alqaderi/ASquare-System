using A.Square.InternalSystem.Persistence.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Website.Content.Persistence;

public sealed class WebsiteContentModelConfigurationContributor : IInternalModelConfigurationContributor
{
    public void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(WebsiteContentModelConfigurationContributor).Assembly);
        WebsiteContentPublicationPointersConfiguration.Configure(modelBuilder);
    }
}
