using A.Square.InternalSystem.Website.Submissions.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalSystem.Website.Submissions.Persistence;

public sealed class ServiceRequestAttachmentConfiguration
    : IEntityTypeConfiguration<ServiceRequestAttachment>
{
    public void Configure(EntityTypeBuilder<ServiceRequestAttachment> builder)
    {
        builder.ToTable("service_request_attachments", "internal");

        builder.HasKey(attachment => attachment.Id);

        builder.Property(attachment => attachment.Id)
            .HasColumnName("id");

        builder.Property(attachment => attachment.ServiceRequestId)
            .HasColumnName("service_request_id")
            .IsRequired();

        builder.Property(attachment => attachment.OriginalFilename)
            .HasColumnName("original_filename")
            .HasMaxLength(255)
            .IsRequired();

        builder.Property(attachment => attachment.StorageKey)
            .HasColumnName("storage_key")
            .HasMaxLength(512)
            .IsRequired();

        builder.Property(attachment => attachment.ContentType)
            .HasColumnName("content_type")
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(attachment => attachment.SizeBytes)
            .HasColumnName("size_bytes")
            .IsRequired();

        builder.Property(attachment => attachment.Checksum)
            .HasColumnName("checksum")
            .HasMaxLength(64)
            .IsFixedLength()
            .IsRequired();

        builder.Property(attachment => attachment.ScanStatus)
            .HasColumnName("scan_status")
            .HasMaxLength(30)
            .IsRequired();

        builder.Property(attachment => attachment.ScannedAt)
            .HasColumnName("scanned_at")
            .IsRequired(false);

        builder.Property(attachment => attachment.UploadedAt)
            .HasColumnName("uploaded_at")
            .IsRequired();

        builder.HasOne<ServiceRequest>()
            .WithMany()
            .HasForeignKey(attachment => attachment.ServiceRequestId)
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired();

        builder.HasIndex(attachment => attachment.StorageKey)
            .IsUnique()
            .HasDatabaseName("ix_service_request_attachments_storage_key");

        builder.HasIndex(attachment => attachment.ServiceRequestId)
            .HasDatabaseName("ix_service_request_attachments_service_request_id");

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "ck_service_request_attachments_size_bytes",
                $"size_bytes > 0 AND size_bytes <= {SubmissionFileLimits.MaxServiceAttachmentBytes}");
            table.HasCheckConstraint(
                "ck_service_request_attachments_scan_status",
                "scan_status IN ('Pending', 'Clean', 'Malicious', 'Failed')");
        });
    }
}
