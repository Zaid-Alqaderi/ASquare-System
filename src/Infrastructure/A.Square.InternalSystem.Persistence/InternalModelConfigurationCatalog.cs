using System.Collections.Immutable;
using A.Square.InternalSystem.Calendar.Persistence;
using A.Square.InternalSystem.FilesRepository.Infrastructure;
using A.Square.InternalSystem.FileStorage.Infrastructure;
using A.Square.InternalSystem.MeetingDetails.Persistence;
using A.Square.InternalSystem.Organization.Persistence;
using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Profiles.Persistence;
using A.Square.InternalSystem.SharedAudit.Persistence;
using A.Square.InternalSystem.TaskManagement.Infrastructure;
using A.Square.InternalSystem.VendorDirectory.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Persistence;

public static class InternalModelConfigurationCatalog
{
    public static ImmutableArray<IInternalModelConfigurationContributor> CreateApprovedContributors() =>
        [
            new OrganizationModelConfigurationContributor(),
            new SharedAuditModelConfigurationContributor(),
            new ProfilesModelConfigurationContributor(),
            new CalendarModelConfigurationContributor(),
            new MeetingDetailsModelConfigurationContributor(),
            new VendorDirectoryModelConfigurationContributor(),
            new TaskManagementModelConfigurationContributor(),
            new FileStorageModelConfigurationContributor(),
            new FilesRepositoryModelConfigurationContributor(),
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
