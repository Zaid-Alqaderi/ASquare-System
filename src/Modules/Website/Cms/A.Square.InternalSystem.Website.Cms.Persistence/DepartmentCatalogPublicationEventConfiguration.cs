using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Website.Cms.Domain;
using A.Square.InternalSystem.Website.Content.Domain;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Website.Cms.Persistence;

public sealed class DepartmentCatalogPublicationEventConfiguration
    : IEntityTypeConfiguration<DepartmentCatalogPublicationEvent>
{
    public void Configure(EntityTypeBuilder<DepartmentCatalogPublicationEvent> builder)
    {
        TypedPublicationEventMapping.MapCommonColumns(
            builder,
            "department_catalog_publication_events",
            eventBuilder =>
            {
                eventBuilder.Property(evt => evt.DepartmentCatalogId)
                    .HasColumnName("department_catalog_id")
                    .IsRequired();
                eventBuilder.Property(evt => evt.DepartmentCatalogRevisionId)
                    .HasColumnName("department_catalog_revision_id")
                    .IsRequired();

                eventBuilder.HasOne<DepartmentCatalogRevision>()
                    .WithMany()
                    .HasForeignKey(evt => new { evt.DepartmentCatalogId, evt.DepartmentCatalogRevisionId })
                    .HasPrincipalKey(revision => new { revision.DepartmentCatalogId, revision.Id })
                    .OnDelete(DeleteBehavior.Restrict)
                    .IsRequired()
                    .HasConstraintName("fk_department_catalog_publication_events_revision");

                eventBuilder.HasAlternateKey(evt => new
                {
                    evt.DepartmentCatalogId,
                    evt.DepartmentCatalogRevisionId,
                    evt.Id,
                })
                    .HasName("ak_department_catalog_publication_events_root_revision_id");

                eventBuilder.HasIndex(evt => new { evt.DepartmentCatalogId, evt.BaselineId })
                    .IsUnique()
                    .HasFilter("actor_kind = 'SystemBaseline'")
                    .HasDatabaseName("ux_department_catalog_publication_events_baseline");
            });
    }
}
