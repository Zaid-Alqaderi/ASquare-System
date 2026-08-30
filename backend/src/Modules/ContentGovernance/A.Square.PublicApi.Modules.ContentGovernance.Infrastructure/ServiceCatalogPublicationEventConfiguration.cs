using A.Square.PublicApi.Modules.ContentGovernance.Domain;
using A.Square.PublicApi.Modules.Departments.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.PublicApi.Modules.ContentGovernance.Infrastructure;

internal sealed class ServiceCatalogPublicationEventConfiguration
    : IEntityTypeConfiguration<ServiceCatalogPublicationEvent>
{
    public void Configure(EntityTypeBuilder<ServiceCatalogPublicationEvent> builder)
    {
        TypedPublicationEventMapping.MapCommonColumns(
            builder,
            "service_catalog_publication_events",
            eventBuilder =>
            {
                eventBuilder.Property(evt => evt.ServiceCatalogId)
                    .HasColumnName("service_catalog_id")
                    .IsRequired();
                eventBuilder.Property(evt => evt.ServiceCatalogRevisionId)
                    .HasColumnName("service_catalog_revision_id")
                    .IsRequired();

                eventBuilder.HasOne<ServiceCatalogRevision>()
                    .WithMany()
                    .HasForeignKey(evt => new { evt.ServiceCatalogId, evt.ServiceCatalogRevisionId })
                    .HasPrincipalKey(revision => new { revision.ServiceCatalogId, revision.Id })
                    .OnDelete(DeleteBehavior.Restrict)
                    .IsRequired()
                    .HasConstraintName("fk_service_catalog_publication_events_revision");

                eventBuilder.HasAlternateKey(evt => new
                {
                    evt.ServiceCatalogId,
                    evt.ServiceCatalogRevisionId,
                    evt.Id,
                })
                    .HasName("ak_service_catalog_publication_events_root_revision_id");

                eventBuilder.HasIndex(evt => new { evt.ServiceCatalogId, evt.BaselineId })
                    .IsUnique()
                    .HasFilter("actor_kind = 'SystemBaseline'")
                    .HasDatabaseName("ux_service_catalog_publication_events_baseline");
            });
    }
}
