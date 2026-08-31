using A.Square.PublicApi.Modules.Careers.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.PublicApi.Modules.Careers.Infrastructure;

internal sealed class CareerOpportunityAuditConfiguration : IEntityTypeConfiguration<CareerOpportunityAudit>
{
    public void Configure(EntityTypeBuilder<CareerOpportunityAudit> builder)
    {
        builder.ToTable("career_opportunity_audit");

        builder.HasKey(audit => audit.Id);

        builder.Property(audit => audit.Id)
            .HasColumnName("id");

        builder.Property(audit => audit.CareerOpportunityId)
            .HasColumnName("career_opportunity_id")
            .IsRequired();

        builder.Property(audit => audit.ActorSubject)
            .HasColumnName("actor_subject")
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(audit => audit.ActorName)
            .HasColumnName("actor_name")
            .HasMaxLength(150)
            .IsRequired();

        builder.Property(audit => audit.Action)
            .HasColumnName("action")
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(audit => audit.SnapshotPayload)
            .HasColumnName("snapshot_payload")
            .HasColumnType("jsonb")
            .IsRequired();

        builder.Property(audit => audit.OccurredAt)
            .HasColumnName("occurred_at")
            .IsRequired();

        builder.Property(audit => audit.CorrelationId)
            .HasColumnName("correlation_id")
            .HasMaxLength(100)
            .IsRequired(false);

        builder.HasOne<CareerOpportunity>()
            .WithMany()
            .HasForeignKey(audit => audit.CareerOpportunityId)
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired();

        builder.HasIndex(audit => audit.CareerOpportunityId)
            .HasDatabaseName("ix_career_opportunity_audit_career_opportunity_id");

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "ck_career_opportunity_audit_action",
                "action IN ('Create', 'Update', 'Open', 'Close', 'Archive')");
        });
    }
}
