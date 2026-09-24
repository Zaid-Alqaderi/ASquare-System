using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Website.Cms.Domain;
using A.Square.InternalSystem.Website.Content.Domain;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Website.Cms.Persistence;

public sealed class ContactChannelPublicationEventConfiguration
    : IEntityTypeConfiguration<ContactChannelPublicationEvent>
{
    public void Configure(EntityTypeBuilder<ContactChannelPublicationEvent> builder)
    {
        TypedPublicationEventMapping.MapCommonColumns(
            builder,
            "contact_channel_publication_events",
            eventBuilder =>
            {
                eventBuilder.Property(evt => evt.ContactChannelId)
                    .HasColumnName("contact_channel_id")
                    .IsRequired();
                eventBuilder.Property(evt => evt.ContactChannelRevisionId)
                    .HasColumnName("contact_channel_revision_id")
                    .IsRequired();

                eventBuilder.HasOne<ContactChannelRevision>()
                    .WithMany()
                    .HasForeignKey(evt => new { evt.ContactChannelId, evt.ContactChannelRevisionId })
                    .HasPrincipalKey(revision => new { revision.ContactChannelId, revision.Id })
                    .OnDelete(DeleteBehavior.Restrict)
                    .IsRequired()
                    .HasConstraintName("fk_contact_channel_publication_events_revision");

                eventBuilder.HasAlternateKey(evt => new
                {
                    evt.ContactChannelId,
                    evt.ContactChannelRevisionId,
                    evt.Id,
                })
                    .HasName("ak_contact_channel_publication_events_root_revision_id");

                eventBuilder.HasIndex(evt => new { evt.ContactChannelId, evt.BaselineId })
                    .IsUnique()
                    .HasFilter("actor_kind = 'SystemBaseline'")
                    .HasDatabaseName("ux_contact_channel_publication_events_baseline");
            });
    }
}
