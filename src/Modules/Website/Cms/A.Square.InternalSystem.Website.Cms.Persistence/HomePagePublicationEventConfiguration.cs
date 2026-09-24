using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Website.Cms.Domain;
using A.Square.InternalSystem.Website.Content.Domain;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Website.Cms.Persistence;

public sealed class HomePagePublicationEventConfiguration
    : IEntityTypeConfiguration<HomePagePublicationEvent>
{
    public void Configure(EntityTypeBuilder<HomePagePublicationEvent> builder)
    {
        TypedPublicationEventMapping.MapCommonColumns(
            builder,
            "home_page_publication_events",
            eventBuilder =>
            {
                eventBuilder.Property(evt => evt.HomePageContentId)
                    .HasColumnName("home_page_content_id")
                    .IsRequired();
                eventBuilder.Property(evt => evt.HomePageContentRevisionId)
                    .HasColumnName("home_page_content_revision_id")
                    .IsRequired();

                eventBuilder.HasOne<HomePageContentRevision>()
                    .WithMany()
                    .HasForeignKey(evt => new { evt.HomePageContentId, evt.HomePageContentRevisionId })
                    .HasPrincipalKey(revision => new { revision.HomePageContentId, revision.Id })
                    .OnDelete(DeleteBehavior.Restrict)
                    .IsRequired()
                    .HasConstraintName("fk_home_page_publication_events_revision");

                eventBuilder.HasAlternateKey(evt => new
                {
                    evt.HomePageContentId,
                    evt.HomePageContentRevisionId,
                    evt.Id,
                })
                    .HasName("ak_home_page_publication_events_root_revision_id");

                eventBuilder.HasIndex(evt => new { evt.HomePageContentId, evt.BaselineId })
                    .IsUnique()
                    .HasFilter("actor_kind = 'SystemBaseline'")
                    .HasDatabaseName("ux_home_page_publication_events_baseline");
            });
    }
}
