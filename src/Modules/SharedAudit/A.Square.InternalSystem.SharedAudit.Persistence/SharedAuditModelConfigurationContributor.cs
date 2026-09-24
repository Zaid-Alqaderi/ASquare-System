using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.SharedAudit.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalSystem.SharedAudit.Persistence;

public sealed class SharedAuditModelConfigurationContributor : IInternalModelConfigurationContributor
{
    public void Configure(ModelBuilder modelBuilder)
    {
        ConfigureSharedAuditEvents(modelBuilder.Entity<SharedAuditEvent>());
    }

    private static void ConfigureSharedAuditEvents(EntityTypeBuilder<SharedAuditEvent> entity)
    {
        entity.ToTable("shared_audit_events", table =>
        {
            table.HasCheckConstraint(
                "ck_shared_audit_events_outcome",
                "outcome IN ('Succeeded', 'Denied')");
            table.HasCheckConstraint(
                "ck_shared_audit_events_actor",
                """
                (actor_kind = 'Employee' AND actor_employee_id IS NOT NULL AND actor_subject_id IS NULL)
                OR
                (actor_kind IN ('Worker', 'MachineClient') AND actor_employee_id IS NULL AND actor_subject_id IS NOT NULL)
                """);
            table.HasCheckConstraint(
                "ck_shared_audit_events_module_code",
                "btrim(module_code) <> ''");
            table.HasCheckConstraint(
                "ck_shared_audit_events_action_code",
                "btrim(action_code) <> ''");
            table.HasCheckConstraint(
                "ck_shared_audit_events_resource_type",
                "btrim(resource_type) <> ''");
            table.HasCheckConstraint(
                "ck_shared_audit_events_snapshot_objects",
                "(before_snapshot IS NULL OR jsonb_typeof(before_snapshot) = 'object') AND (after_snapshot IS NULL OR jsonb_typeof(after_snapshot) = 'object')");
            table.HasCheckConstraint(
                "ck_shared_audit_events_snapshot_schema_version",
                """
                (
                    before_snapshot IS NULL
                    AND after_snapshot IS NULL
                    AND snapshot_schema_version IS NULL
                )
                OR
                (
                    (before_snapshot IS NOT NULL OR after_snapshot IS NOT NULL)
                    AND snapshot_schema_version IS NOT NULL
                    AND snapshot_schema_version >= 1
                )
                """);
        });

        entity.HasKey(x => x.Id).HasName("pk_shared_audit_events");
        entity.Property(x => x.ModuleCode).HasMaxLength(64).IsRequired();
        entity.Property(x => x.ActionCode).HasMaxLength(128).IsRequired();
        entity.Property(x => x.ResourceType).HasMaxLength(128).IsRequired();
        entity.Property(x => x.Outcome).HasMaxLength(32).IsRequired();
        entity.Property(x => x.BeforeSnapshot).HasColumnType("jsonb");
        entity.Property(x => x.AfterSnapshot).HasColumnType("jsonb");
        entity.Property(x => x.ActorKind).HasMaxLength(32).IsRequired().HasDefaultValue(SharedAuditActorKinds.Employee);
        entity.Property(x => x.ActorEmployeeId);
        entity.Property(x => x.ActorSubjectId);
        entity.Property(x => x.CorrelationId).IsRequired();
        entity.Property(x => x.OccurredAt).IsRequired();

        entity.HasIndex(x => x.OccurredAt)
            .IsDescending()
            .HasDatabaseName("ix_shared_audit_events_occurred_at");
        entity.HasIndex(x => new { x.ActorEmployeeId, x.OccurredAt })
            .IsDescending(false, true)
            .HasDatabaseName("ix_shared_audit_events_actor_occurred");
        entity.HasIndex(x => new { x.ResourceType, x.ResourceId, x.OccurredAt })
            .IsDescending(false, false, true)
            .HasFilter("resource_id IS NOT NULL")
            .HasDatabaseName("ix_shared_audit_events_resource");
        entity.HasIndex(x => x.CorrelationId)
            .HasDatabaseName("ix_shared_audit_events_correlation_id");
    }
}
