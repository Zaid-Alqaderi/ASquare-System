using A.Square.InternalSystem.Calendar.Domain;
using A.Square.InternalSystem.FilesRepository.Domain;
using A.Square.InternalSystem.MeetingDetails.Domain;
using A.Square.InternalSystem.VendorDirectory.Domain;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;
using Microsoft.EntityFrameworkCore.Metadata.Conventions.Infrastructure;

namespace A.Square.InternalSystem.Persistence;

/// <summary>
/// Prevents EF from creating convention indexes on foreign keys that D-009 / D-010 / D-012 / D-014 did not ratify.
/// </summary>
internal sealed class SuppressUnratifiedForeignKeyIndexConvention : ForeignKeyIndexConvention
{
    public SuppressUnratifiedForeignKeyIndexConvention(ProviderConventionSetBuilderDependencies dependencies)
        : base(dependencies)
    {
    }

    protected override IConventionIndex? CreateIndex(
        IReadOnlyList<IConventionProperty> properties,
        bool unique,
        IConventionEntityTypeBuilder entityTypeBuilder)
    {
        if (ShouldSuppress(entityTypeBuilder.Metadata.ClrType, properties))
        {
            return null;
        }

        return base.CreateIndex(properties, unique, entityTypeBuilder);
    }

    private static bool ShouldSuppress(Type? entityType, IReadOnlyList<IConventionProperty> properties)
    {
        if (entityType == typeof(RepositoryFile) &&
            properties.Count == 2 &&
            properties[0].Name == nameof(RepositoryFile.Id) &&
            properties[1].Name == nameof(RepositoryFile.CurrentVersionId))
        {
            return true;
        }

        if (properties.Count != 1)
        {
            return false;
        }

        var propertyName = properties[0].Name;
        return (entityType == typeof(CalendarEntry) &&
                propertyName is nameof(CalendarEntry.ArchivedByEmployeeId)
                    or nameof(CalendarEntry.CancelledByEmployeeId))
            || (entityType == typeof(CalendarEntryParticipant) &&
                propertyName is nameof(CalendarEntryParticipant.AddedByEmployeeId)
                    or nameof(CalendarEntryParticipant.EmployeeId))
            || (entityType == typeof(MeetingNote) &&
                propertyName == nameof(MeetingNote.AuthorEmployeeId))
            || (entityType == typeof(MeetingDiscussionPoint) &&
                propertyName == nameof(MeetingDiscussionPoint.AuthorEmployeeId))
            || (entityType == typeof(MeetingDecision) &&
                propertyName == nameof(MeetingDecision.AuthorEmployeeId))
            || (entityType == typeof(MeetingActionItem) &&
                propertyName is nameof(MeetingActionItem.OwnerEmployeeId)
                    or nameof(MeetingActionItem.AuthorEmployeeId))
            || (entityType == typeof(Vendor) &&
                propertyName is nameof(Vendor.CreatedByEmployeeId)
                    or nameof(Vendor.ArchivedByEmployeeId));
    }
}
