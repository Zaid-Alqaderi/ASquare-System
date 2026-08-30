using A.Square.PublicApi.Modules.CompanyContent.Domain;
using A.Square.PublicApi.Modules.ContentGovernance.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.PublicApi.Modules.ContentGovernance.Infrastructure;

internal sealed class ContactCatalogPublicationEventConfiguration
    : IEntityTypeConfiguration<ContactCatalogPublicationEvent>
{
    public void Configure(EntityTypeBuilder<ContactCatalogPublicationEvent> builder)
    {
        TypedPublicationEventMapping.MapCommonColumns(
            builder,
            "contact_catalog_publication_events",
            eventBuilder =>
            {
                eventBuilder.Property(evt => evt.ContactCatalogId)
                    .HasColumnName("contact_catalog_id")
                    .IsRequired();
                eventBuilder.Property(evt => evt.ContactCatalogRevisionId)
                    .HasColumnName("contact_catalog_revision_id")
                    .IsRequired();

                eventBuilder.HasOne<ContactCatalogRevision>()
                    .WithMany()
                    .HasForeignKey(evt => new { evt.ContactCatalogId, evt.ContactCatalogRevisionId })
                    .HasPrincipalKey(revision => new { revision.ContactCatalogId, revision.Id })
                    .OnDelete(DeleteBehavior.Restrict)
                    .IsRequired()
                    .HasConstraintName("fk_contact_catalog_publication_events_revision");

                eventBuilder.HasAlternateKey(evt => new
                {
                    evt.ContactCatalogId,
                    evt.ContactCatalogRevisionId,
                    evt.Id,
                })
                    .HasName("ak_contact_catalog_publication_events_root_revision_id");

                eventBuilder.HasIndex(evt => new { evt.ContactCatalogId, evt.BaselineId })
                    .IsUnique()
                    .HasFilter("actor_kind = 'SystemBaseline'")
                    .HasDatabaseName("ux_contact_catalog_publication_events_baseline");
            });
    }
}
