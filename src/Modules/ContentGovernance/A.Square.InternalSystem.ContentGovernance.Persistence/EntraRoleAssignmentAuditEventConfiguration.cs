using A.Square.InternalSystem.ContentGovernance.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalSystem.ContentGovernance.Persistence;

public sealed class EntraRoleAssignmentAuditEventConfiguration
    : IEntityTypeConfiguration<EntraRoleAssignmentAuditEvent>
{
    public void Configure(EntityTypeBuilder<EntraRoleAssignmentAuditEvent> builder)
    {
        builder.ToTable("entra_role_assignment_audit_events", "internal");

        builder.HasKey(evt => evt.Id);

        builder.Property(evt => evt.Id)
            .HasColumnName("id");

        builder.Property(evt => evt.TenantId)
            .HasColumnName("tenant_id")
            .IsRequired();

        builder.Property(evt => evt.EntraEventId)
            .HasColumnName("entra_event_id")
            .HasMaxLength(128)
            .IsRequired();

        builder.Property(evt => evt.EventTimestamp)
            .HasColumnName("event_timestamp")
            .IsRequired();

        builder.Property(evt => evt.ActorObjectId)
            .HasColumnName("actor_object_id")
            .IsRequired(false);

        builder.Property(evt => evt.ActorObjectType)
            .HasColumnName("actor_object_type")
            .HasMaxLength(80)
            .IsRequired(false);

        builder.Property(evt => evt.TargetObjectId)
            .HasColumnName("target_object_id")
            .IsRequired(false);

        builder.Property(evt => evt.TargetObjectType)
            .HasColumnName("target_object_type")
            .HasMaxLength(80)
            .IsRequired(false);

        builder.Property(evt => evt.GroupOrRoleId)
            .HasColumnName("group_or_role_id")
            .IsRequired(false);

        builder.Property(evt => evt.Operation)
            .HasColumnName("operation")
            .HasMaxLength(80)
            .IsRequired();

        builder.Property(evt => evt.OldMembershipJson)
            .HasColumnName("old_membership_json")
            .HasMaxLength(4000)
            .IsRequired(false);

        builder.Property(evt => evt.NewMembershipJson)
            .HasColumnName("new_membership_json")
            .HasMaxLength(4000)
            .IsRequired(false);

        builder.Property(evt => evt.ResultStatus)
            .HasColumnName("result_status")
            .HasMaxLength(80)
            .IsRequired(false);

        builder.Property(evt => evt.CorrelationId)
            .HasColumnName("correlation_id")
            .HasMaxLength(128)
            .IsRequired(false);

        builder.Property(evt => evt.RawEventChecksum)
            .HasColumnName("raw_event_checksum")
            .HasMaxLength(128)
            .IsRequired();

        builder.Property(evt => evt.IngestedAt)
            .HasColumnName("ingested_at")
            .IsRequired();

        builder.HasIndex(evt => new { evt.TenantId, evt.EntraEventId })
            .IsUnique()
            .HasDatabaseName("ux_entra_role_assignment_audit_events_tenant_event");
    }
}
