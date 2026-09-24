using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Website.Cms.Domain;
using A.Square.InternalSystem.Website.Content.Domain;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Website.Cms.Persistence;

public sealed class ContactPagePublicationEventConfiguration
    : IEntityTypeConfiguration<ContactPagePublicationEvent>
{
    public void Configure(EntityTypeBuilder<ContactPagePublicationEvent> builder)
    {
        TypedPublicationEventMapping.MapCommonColumns(
            builder,
            "contact_page_publication_events",
            eventBuilder =>
            {
                eventBuilder.Property(evt => evt.ContactPageContentId)
                    .HasColumnName("contact_page_content_id")
                    .IsRequired();
                eventBuilder.Property(evt => evt.ContactPageContentRevisionId)
                    .HasColumnName("contact_page_content_revision_id")
                    .IsRequired();

                eventBuilder.HasOne<ContactPageContentRevision>()
                    .WithMany()
                    .HasForeignKey(evt => new { evt.ContactPageContentId, evt.ContactPageContentRevisionId })
                    .HasPrincipalKey(revision => new { revision.ContactPageContentId, revision.Id })
                    .OnDelete(DeleteBehavior.Restrict)
                    .IsRequired()
                    .HasConstraintName("fk_contact_page_publication_events_revision");

                eventBuilder.HasAlternateKey(evt => new
                {
                    evt.ContactPageContentId,
                    evt.ContactPageContentRevisionId,
                    evt.Id,
                })
                    .HasName("ak_contact_page_publication_events_root_revision_id");

                eventBuilder.HasIndex(evt => new { evt.ContactPageContentId, evt.BaselineId })
                    .IsUnique()
                    .HasFilter("actor_kind = 'SystemBaseline'")
                    .HasDatabaseName("ux_contact_page_publication_events_baseline");
            });
    }
}
