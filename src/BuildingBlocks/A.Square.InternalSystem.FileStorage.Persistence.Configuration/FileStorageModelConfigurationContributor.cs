using A.Square.InternalSystem.Persistence.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalSystem.FileStorage.Persistence.Configuration;

/// <summary>Shared write boundary for private stored-object metadata.</summary>
public interface IStoredFileObjectLifecycle
{
    void Stage(NewStoredFileObject fileObject);

    Task SetScanResultAsync(Guid storedFileObjectId, string scanStatus, DateTimeOffset scannedAt, CancellationToken cancellationToken);
}

public sealed record NewStoredFileObject(
    Guid Id,
    string BlobContainer,
    string BlobKey,
    string ContentType,
    long SizeBytes,
    string Sha256Hash,
    DateTimeOffset CreatedAt);

public sealed class StoredFileObjectLifecycle(IInternalSystemDbSession db) : IStoredFileObjectLifecycle
{
    public void Stage(NewStoredFileObject fileObject)
    {
        ArgumentNullException.ThrowIfNull(fileObject);
        db.Add(new StoredFileObjectEntity
        {
            Id = fileObject.Id,
            BlobContainer = fileObject.BlobContainer,
            BlobKey = fileObject.BlobKey,
            ContentType = fileObject.ContentType,
            SizeBytes = fileObject.SizeBytes,
            Sha256Hash = fileObject.Sha256Hash,
            ScanStatus = "Pending",
            CreatedAt = fileObject.CreatedAt,
        });
    }

    public async Task SetScanResultAsync(
        Guid storedFileObjectId,
        string scanStatus,
        DateTimeOffset scannedAt,
        CancellationToken cancellationToken)
    {
        var fileObject = await db.Set<StoredFileObjectEntity>()
            .SingleAsync(candidate => candidate.Id == storedFileObjectId, cancellationToken);
        fileObject.ScanStatus = scanStatus;
        fileObject.ScannedAt = scannedAt;
    }
}

/// <summary>
/// Shared private-object metadata used by Files, Profiles and Chat. This mapping
/// owns the table shape while consuming features own their relationship rows.
/// </summary>
public sealed class FileStorageModelConfigurationContributor : IInternalModelConfigurationContributor
{
    public void Configure(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        ConfigureStoredFileObjects(modelBuilder.Entity<StoredFileObjectEntity>());
    }

    private static void ConfigureStoredFileObjects(EntityTypeBuilder<StoredFileObjectEntity> builder)
    {
        builder.ToTable("stored_file_objects", table =>
        {
            table.HasCheckConstraint("ck_stored_file_objects_size", "\"size_bytes\" > 0");
            table.HasCheckConstraint("ck_stored_file_objects_scan_status", "\"scan_status\" IN ('Pending', 'Clean', 'Infected', 'Failed')");
        });
        builder.HasKey(entity => entity.Id).HasName("pk_stored_file_objects");
        builder.Property(entity => entity.Id).HasColumnName("id");
        builder.Property(entity => entity.BlobContainer).HasColumnName("blob_container").HasMaxLength(128).IsRequired();
        builder.Property(entity => entity.BlobKey).HasColumnName("blob_key").HasMaxLength(512).IsRequired();
        builder.Property(entity => entity.ContentType).HasColumnName("content_type").HasMaxLength(128).IsRequired();
        builder.Property(entity => entity.SizeBytes).HasColumnName("size_bytes").IsRequired();
        builder.Property(entity => entity.Sha256Hash).HasColumnName("sha256_hash").HasMaxLength(64).IsRequired();
        builder.Property(entity => entity.ScanStatus).HasColumnName("scan_status").HasMaxLength(16).IsRequired();
        builder.Property(entity => entity.ScannedAt).HasColumnName("scanned_at");
        builder.Property(entity => entity.CreatedAt).HasColumnName("created_at").IsRequired();
        builder.HasIndex(entity => new { entity.BlobContainer, entity.BlobKey })
            .HasDatabaseName("ux_stored_file_objects_container_key")
            .IsUnique();
        builder.HasIndex(entity => entity.Sha256Hash).HasDatabaseName("ix_stored_file_objects_sha256_hash");
    }
}

internal sealed class StoredFileObjectEntity
{
    public Guid Id { get; set; }
    public string BlobContainer { get; set; } = string.Empty;
    public string BlobKey { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public string Sha256Hash { get; set; } = string.Empty;
    public string ScanStatus { get; set; } = "Pending";
    public DateTimeOffset? ScannedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
