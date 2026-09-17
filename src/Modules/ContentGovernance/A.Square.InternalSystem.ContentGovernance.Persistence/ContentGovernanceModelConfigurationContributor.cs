using A.Square.InternalSystem.Persistence.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.ContentGovernance.Persistence;

/// <summary>
/// Deferred owner for general Entra role/membership audit ingest.
/// Not website-specific; not relocated into Website.Content or Identity/Organization this phase.
/// </summary>
public sealed class ContentGovernanceModelConfigurationContributor : IInternalModelConfigurationContributor
{
    public void Configure(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ContentGovernanceModelConfigurationContributor).Assembly);
}
