using A.Square.InternalSystem.Website.Cms.Domain;
using A.Square.InternalSystem.Website.Content.Domain;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Website.Cms.Persistence;

public sealed class ContentBaselineApplicationConfiguration : IEntityTypeConfiguration<ContentBaselineApplication>
{
    public void Configure(EntityTypeBuilder<ContentBaselineApplication> builder)
    {
        builder.ToTable("content_baseline_applications", "internal");

        builder.HasKey(application => application.Id);

        builder.Property(application => application.Id)
            .HasColumnName("id");

        builder.Property(application => application.BaselineId)
            .HasColumnName("baseline_id")
            .HasMaxLength(64)
            .IsRequired();

        builder.Property(application => application.ContentChecksum)
            .HasColumnName("content_checksum")
            .HasMaxLength(64)
            .IsRequired();

        builder.Property(application => application.AppliedAt)
            .HasColumnName("applied_at")
            .IsRequired();

        builder.Property(application => application.SystemActorCode)
            .HasColumnName("system_actor_code")
            .HasMaxLength(64)
            .IsRequired();

        builder.Property(application => application.MigrationCorrelationId)
            .HasColumnName("migration_correlation_id")
            .IsRequired();

        builder.HasIndex(application => application.BaselineId)
            .IsUnique()
            .HasDatabaseName("ux_content_baseline_applications_baseline_id");

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "ck_content_baseline_applications_content_checksum",
                "content_checksum ~ '^[0-9a-f]{64}$'");
            table.HasCheckConstraint(
                "ck_content_baseline_applications_system_actor_code",
                "system_actor_code = 'wp14-baseline-migration'");
        });
    }
}
