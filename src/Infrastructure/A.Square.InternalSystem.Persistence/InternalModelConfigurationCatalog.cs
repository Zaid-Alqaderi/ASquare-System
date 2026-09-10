using System.Collections.Immutable;
using A.Square.InternalSystem.Identity.Persistence;
using A.Square.InternalSystem.Organization.Persistence;
using A.Square.InternalSystem.Persistence.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Persistence;

public static class InternalModelConfigurationCatalog
{
    public static ImmutableArray<IInternalModelConfigurationContributor> CreateApprovedContributors() =>
        [new IdentityModelConfigurationContributor(), new OrganizationModelConfigurationContributor()];

    public static void Apply(
        ModelBuilder modelBuilder,
        IEnumerable<IInternalModelConfigurationContributor> contributors)
    {
        foreach (var contributor in contributors.OrderBy(
                     contributor => contributor.GetType().FullName,
                     StringComparer.Ordinal))
        {
            contributor.Configure(modelBuilder);
        }
    }
}
