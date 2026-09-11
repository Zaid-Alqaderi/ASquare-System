using A.Square.InternalSystem.Identity.Domain.Workers;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalSystem.Identity.Persistence.Configurations;

internal sealed class WorkerConfiguration : IEntityTypeConfiguration<Worker>
{
    public void Configure(EntityTypeBuilder<Worker> builder)
    {
        builder.ToTable("identity_workers", table =>
        {
            table.HasCheckConstraint("ck_identity_workers_status", "status IN ('Active', 'Disabled')");
            table.HasCheckConstraint("ck_identity_workers_secret_hash", "secret_hash ~ '^[a-f0-9]{64}$'");
            table.HasCheckConstraint("ck_identity_workers_previous_secret_hash", "previous_secret_hash IS NULL OR previous_secret_hash ~ '^[a-f0-9]{64}$'");
            table.HasCheckConstraint("ck_identity_workers_previous_secret", "(previous_secret_hash IS NULL) = (previous_secret_expires_at IS NULL)");
            table.HasCheckConstraint("ck_identity_workers_name", "btrim(name) <> ''");
        });
        builder.HasKey(worker => worker.Id).HasName("pk_identity_workers");
        builder.Property(worker => worker.Id).HasColumnName("id");
        builder.Property(worker => worker.Name).HasColumnName("name").HasMaxLength(100).IsRequired();
        builder.Property(worker => worker.SecretHash).HasColumnName("secret_hash").HasMaxLength(64).IsRequired();
        builder.Property(worker => worker.PreviousSecretHash).HasColumnName("previous_secret_hash").HasMaxLength(64);
        builder.Property(worker => worker.PreviousSecretExpiresAt).HasColumnName("previous_secret_expires_at").HasColumnType("timestamp with time zone");
        builder.Property(worker => worker.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(worker => worker.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(worker => worker.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(worker => worker.DisabledAt).HasColumnName("disabled_at").HasColumnType("timestamp with time zone");
        builder.HasIndex(worker => worker.Name).IsUnique().HasDatabaseName("ux_identity_workers_name");
        builder.HasIndex(worker => worker.SecretHash).IsUnique().HasDatabaseName("ux_identity_workers_secret_hash");
    }
}
