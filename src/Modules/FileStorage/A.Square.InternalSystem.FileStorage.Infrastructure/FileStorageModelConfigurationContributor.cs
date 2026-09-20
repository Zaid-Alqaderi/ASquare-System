using A.Square.InternalSystem.FileStorage.Domain;
using A.Square.InternalSystem.Persistence.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalSystem.FileStorage.Infrastructure;

public sealed class FileStorageModelConfigurationContributor : IInternalModelConfigurationContributor
{
    public void Configure(ModelBuilder modelBuilder) =>
        ConfigureStoredFileObjects(modelBuilder.Entity<StoredFileObject>());

    private static void ConfigureStoredFileObjects(EntityTypeBuilder<StoredFileObject> entity)
    {
        entity.ToTable("stored_file_objects", table =>
        {
            table.HasCheckConstraint(
                "ck_stored_file_objects_size_bytes",
                "size_bytes BETWEEN 1 AND 104857600");
            table.HasCheckConstraint(
                "ck_stored_file_objects_content_type",
                "length(btrim(content_type, E' \\t\\n\\r')) BETWEEN 1 AND 255 AND position('/' in content_type) > 1");
            table.HasCheckConstraint(
                "ck_stored_file_objects_container",
                "length(btrim(blob_container, E' \\t\\n\\r')) BETWEEN 3 AND 63");
            table.HasCheckConstraint(
                "ck_stored_file_objects_blob_key",
                "length(btrim(blob_key, E' \\t\\n\\r')) BETWEEN 1 AND 1024");
            table.HasCheckConstraint(
                "ck_stored_file_objects_sha256",
                "sha256_hash ~ '^[0-9a-f]{64}$'");
            table.HasCheckConstraint(
                "ck_stored_file_objects_scan_status",
                "scan_status IN ('Pending', 'Clean', 'Infected', 'Failed')");
            table.HasCheckConstraint(
                "ck_stored_file_objects_scan_pair",
                """
                (scan_status = 'Pending' AND scanned_at IS NULL)
                OR
                (scan_status <> 'Pending' AND scanned_at IS NOT NULL)
                """);
        });

        entity.HasKey(fileObject => fileObject.Id).HasName("pk_stored_file_objects");
        entity.Property(fileObject => fileObject.BlobContainer).HasMaxLength(63).IsRequired();
        entity.Property(fileObject => fileObject.BlobKey).HasMaxLength(1024).IsRequired();
        entity.Property(fileObject => fileObject.ContentType).HasMaxLength(255).IsRequired();
        entity.Property(fileObject => fileObject.Sha256Hash).HasMaxLength(64).IsFixedLength().IsRequired();
        entity.Property(fileObject => fileObject.ScanStatus).HasMaxLength(16).IsRequired();
        entity.Ignore(fileObject => fileObject.IsClean);
        entity.HasIndex(fileObject => fileObject.Sha256Hash)
            .HasDatabaseName("ix_stored_file_objects_sha256_hash");
    }
}
