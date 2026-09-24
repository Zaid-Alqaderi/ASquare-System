using A.Square.InternalSystem.Services.Domain;
using A.Square.InternalSystem.Website.Content.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalSystem.Website.Content.Persistence;

public sealed class ServicePublicationEventConfiguration
    : IEntityTypeConfiguration<ServicePublicationEvent>
{
    public void Configure(EntityTypeBuilder<ServicePublicationEvent> builder)
    {
        TypedPublicationEventMapping.MapCommonColumns(
            builder,
            "service_publication_events",
            eventBuilder =>
            {
                eventBuilder.Property(evt => evt.ServiceId)
                    .HasColumnName("service_id")
                    .IsRequired();
                eventBuilder.Property(evt => evt.ServiceRevisionId)
                    .HasColumnName("service_revision_id")
                    .IsRequired();

                eventBuilder.HasOne<ServiceRevision>()
                    .WithMany()
                    .HasForeignKey(evt => new { evt.ServiceId, evt.ServiceRevisionId })
                    .HasPrincipalKey(revision => new { revision.ServiceId, revision.Id })
                    .OnDelete(DeleteBehavior.Restrict)
                    .IsRequired()
                    .HasConstraintName("fk_service_publication_events_revision");

                eventBuilder.HasAlternateKey(evt => new
                {
                    evt.ServiceId,
                    evt.ServiceRevisionId,
                    evt.Id,
                })
                    .HasName("ak_service_publication_events_root_revision_id");

                eventBuilder.HasIndex(evt => new { evt.ServiceId, evt.BaselineId })
                    .IsUnique()
                    .HasFilter("actor_kind = 'SystemBaseline'")
                    .HasDatabaseName("ux_service_publication_events_baseline");
            });
    }
}
