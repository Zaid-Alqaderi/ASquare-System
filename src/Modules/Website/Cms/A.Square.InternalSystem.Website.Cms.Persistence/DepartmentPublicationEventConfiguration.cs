using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Website.Cms.Domain;
using A.Square.InternalSystem.Website.Content.Domain;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Website.Cms.Persistence;

public sealed class DepartmentPublicationEventConfiguration
    : IEntityTypeConfiguration<DepartmentPublicationEvent>
{
    public void Configure(EntityTypeBuilder<DepartmentPublicationEvent> builder)
    {
        TypedPublicationEventMapping.MapCommonColumns(
            builder,
            "department_publication_events",
            eventBuilder =>
            {
                eventBuilder.Property(evt => evt.DepartmentId)
                    .HasColumnName("department_id")
                    .IsRequired();
                eventBuilder.Property(evt => evt.DepartmentRevisionId)
                    .HasColumnName("department_revision_id")
                    .IsRequired();

                eventBuilder.HasOne<DepartmentRevision>()
                    .WithMany()
                    .HasForeignKey(evt => new { evt.DepartmentId, evt.DepartmentRevisionId })
                    .HasPrincipalKey(revision => new { revision.DepartmentId, revision.Id })
                    .OnDelete(DeleteBehavior.Restrict)
                    .IsRequired()
                    .HasConstraintName("fk_department_publication_events_revision");

                eventBuilder.HasAlternateKey(evt => new
                {
                    evt.DepartmentId,
                    evt.DepartmentRevisionId,
                    evt.Id,
                })
                    .HasName("ak_department_publication_events_root_revision_id");

                eventBuilder.HasIndex(evt => new { evt.DepartmentId, evt.BaselineId })
                    .IsUnique()
                    .HasFilter("actor_kind = 'SystemBaseline'")
                    .HasDatabaseName("ux_department_publication_events_baseline");
            });
    }
}
