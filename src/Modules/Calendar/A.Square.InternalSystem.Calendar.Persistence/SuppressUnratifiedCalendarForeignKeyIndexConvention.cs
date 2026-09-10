using A.Square.InternalSystem.Calendar.Domain;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;
using Microsoft.EntityFrameworkCore.Metadata.Conventions.Infrastructure;

namespace A.Square.InternalSystem.Calendar.Persistence;

/// <summary>
/// Prevents EF from creating convention indexes on Calendar foreign keys that D-009 did not ratify.
/// Replaces <see cref="ForeignKeyIndexConvention"/> so the indexes are never created, including during
/// model finalization. PostgreSQL FK enforcement is unchanged.
/// </summary>
public sealed class SuppressUnratifiedCalendarForeignKeyIndexConvention : ForeignKeyIndexConvention
{
    public SuppressUnratifiedCalendarForeignKeyIndexConvention(ProviderConventionSetBuilderDependencies dependencies)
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
                    or nameof(CalendarEntryParticipant.EmployeeId));
    }
}
