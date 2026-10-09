using System.Collections.Immutable;
using A.Square.InternalSystem.Calendar.Persistence;
using A.Square.InternalSystem.Careers.Persistence;
using A.Square.InternalSystem.Chat.Persistence;
using A.Square.InternalSystem.FilesRepository.Persistence;
using FileStorageInfra = A.Square.InternalSystem.FileStorage.Persistence;
using A.Square.InternalSystem.Identity.Persistence;
using A.Square.InternalSystem.Leave.Persistence;
using A.Square.InternalSystem.MeetingDetails.Persistence;
using A.Square.InternalSystem.Notes.Persistence;
using A.Square.InternalSystem.Organization.Persistence;
using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Profiles.Persistence;
using A.Square.InternalSystem.Projects.Persistence;
using A.Square.InternalSystem.Reports.Persistence;
using A.Square.InternalSystem.Services.Persistence;
using A.Square.InternalSystem.SharedAudit.Persistence;
using A.Square.InternalSystem.TaskManagement.Persistence;
using A.Square.InternalSystem.VendorDirectory.Persistence;
using A.Square.InternalSystem.Website.Cms.Persistence;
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
            new FileStorageInfra.FileStorageModelConfigurationContributor(),
            new IdentityModelConfigurationContributor(),
            new OrganizationModelConfigurationContributor(),
            new ServicesModelConfigurationContributor(),
            new WebsiteCmsModelConfigurationContributor(),
            new WebsiteContentModelConfigurationContributor(),
            new WebsiteSubmissionsModelConfigurationContributor(),
            new SharedAuditModelConfigurationContributor(),
            new ProfilesModelConfigurationContributor(),
            new CalendarModelConfigurationContributor(),
            new MeetingDetailsModelConfigurationContributor(),
            new VendorDirectoryModelConfigurationContributor(),
            new TaskManagementModelConfigurationContributor(),
            new FilesRepositoryModelConfigurationContributor(),
            new ProjectsModelConfigurationContributor(),
            new ReportsModelConfigurationContributor(),
            new NotesModelConfigurationContributor(),
            new LeaveModelConfigurationContributor(),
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
