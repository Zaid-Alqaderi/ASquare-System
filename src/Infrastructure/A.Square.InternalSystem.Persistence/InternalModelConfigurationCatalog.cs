using System.Collections.Immutable;
using A.Square.InternalSystem.Careers.Persistence;
using A.Square.InternalSystem.Chat.Persistence.Configuration;
using A.Square.InternalSystem.ContentGovernance.Persistence;
using A.Square.InternalSystem.FileStorage.Persistence.Configuration;
using A.Square.InternalSystem.Identity.Persistence;
using A.Square.InternalSystem.Organization.Persistence;
using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Services.Persistence;
using A.Square.InternalSystem.Website.Content.Persistence;
using A.Square.InternalSystem.Website.Submissions.Persistence;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Persistence;

public static class InternalModelConfigurationCatalog
{
    public static ImmutableArray<IInternalModelConfigurationContributor> CreateApprovedContributors() =>
        [
            new CareersModelConfigurationContributor(),
            new ChatEntityModelContributor(),
            new ContentGovernanceModelConfigurationContributor(),
            new FileStorageModelConfigurationContributor(),
            new IdentityModelConfigurationContributor(),
            new OrganizationModelConfigurationContributor(),
            new ServicesModelConfigurationContributor(),
            new WebsiteContentModelConfigurationContributor(),
            new WebsiteSubmissionsModelConfigurationContributor(),
        ];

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
