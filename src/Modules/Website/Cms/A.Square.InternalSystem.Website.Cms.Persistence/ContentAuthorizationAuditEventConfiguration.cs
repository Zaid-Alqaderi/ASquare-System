using A.Square.InternalSystem.Website.Cms.Domain;
using A.Square.InternalSystem.Website.Content.Domain;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Website.Cms.Persistence;

public sealed class ContentAuthorizationAuditEventConfiguration
    : IEntityTypeConfiguration<ContentAuthorizationAuditEvent>
{
    public void Configure(EntityTypeBuilder<ContentAuthorizationAuditEvent> builder)
    {
        builder.ToTable("content_authorization_audit_events", "internal");

        builder.HasKey(evt => evt.Id);

        builder.Property(evt => evt.Id)
            .HasColumnName("id");

        builder.Property(evt => evt.OccurredAt)
            .HasColumnName("occurred_at")
            .IsRequired();

        builder.Property(evt => evt.ActorTenantId)
            .HasColumnName("actor_tenant_id")
            .IsRequired();

        builder.Property(evt => evt.ActorObjectId)
            .HasColumnName("actor_object_id")
            .IsRequired();

        builder.Property(evt => evt.Action)
            .HasColumnName("action")
            .HasMaxLength(80)
            .IsRequired();

        builder.Property(evt => evt.SubjectKind)
            .HasColumnName("subject_kind")
            .HasMaxLength(80)
            .IsRequired();

        builder.Property(evt => evt.SubjectId)
            .HasColumnName("subject_id")
            .IsRequired();

        builder.Property(evt => evt.RevisionId)
            .HasColumnName("revision_id")
            .IsRequired(false);

        builder.Property(evt => evt.Result)
            .HasColumnName("result")
            .HasMaxLength(40)
            .IsRequired();

        builder.Property(evt => evt.CorrelationId)
            .HasColumnName("correlation_id")
            .IsRequired(false);

        builder.Property(evt => evt.DetailChecksum)
            .HasColumnName("detail_checksum")
            .HasMaxLength(128)
            .IsRequired(false);

        builder.ToTable(table =>
            table.HasCheckConstraint(
                "ck_content_authorization_audit_events_result",
                "result IN ('Succeeded', 'Rejected', 'Failed')"));
    }
}
