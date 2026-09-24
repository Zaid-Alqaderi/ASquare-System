using A.Square.InternalSystem.Website.Submissions.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalSystem.Website.Submissions.Persistence;

public sealed class CvFileConfiguration : IEntityTypeConfiguration<CvFile>
{
    public void Configure(EntityTypeBuilder<CvFile> builder)
    {
        builder.ToTable("cv_files", "internal");

        builder.HasKey(file => file.Id);

        builder.Property(file => file.Id)
            .HasColumnName("id");

        builder.Property(file => file.ApplicationId)
            .HasColumnName("application_id")
            .IsRequired();

        builder.Property(file => file.OriginalFilename)
            .HasColumnName("original_filename")
            .HasMaxLength(255)
            .IsRequired();

        builder.Property(file => file.StorageKey)
            .HasColumnName("storage_key")
            .HasMaxLength(512)
            .IsRequired();

        builder.Property(file => file.ContentType)
            .HasColumnName("content_type")
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(file => file.SizeBytes)
            .HasColumnName("size_bytes")
            .IsRequired();

        builder.Property(file => file.Checksum)
            .HasColumnName("checksum")
            .HasMaxLength(64)
            .IsFixedLength()
            .IsRequired();

        builder.Property(file => file.ScanStatus)
            .HasColumnName("scan_status")
            .HasMaxLength(30)
            .IsRequired();

        builder.Property(file => file.ScannedAt)
            .HasColumnName("scanned_at")
            .IsRequired(false);

        builder.Property(file => file.UploadedAt)
            .HasColumnName("uploaded_at")
            .IsRequired();

        builder.HasOne<CareerApplication>()
            .WithMany()
            .HasForeignKey(file => file.ApplicationId)
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired();

        builder.HasIndex(file => file.ApplicationId)
            .IsUnique()
            .HasDatabaseName("ix_cv_files_application_id");

        builder.HasIndex(file => file.StorageKey)
            .IsUnique()
            .HasDatabaseName("ix_cv_files_storage_key");

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "ck_cv_files_size_bytes",
                $"size_bytes > 0 AND size_bytes <= {SubmissionFileLimits.MaxCareerCvBytes}");
            table.HasCheckConstraint(
                "ck_cv_files_scan_status",
                "scan_status IN ('Pending', 'Clean', 'Malicious', 'Failed')");
        });
    }
}
