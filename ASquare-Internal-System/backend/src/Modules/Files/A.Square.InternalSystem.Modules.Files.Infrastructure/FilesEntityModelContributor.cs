using A.Square.InternalSystem.Foundation.Domain;
using A.Square.InternalSystem.Modules.Files.Domain;
using A.Square.InternalSystem.Persistence;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Modules.Files.Infrastructure;

public sealed class FilesEntityModelContributor : IEntityModelContributor
{
    public void ApplyConfigurations(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<StoredFileObject>(entity =>
        {
            entity.ToTable("stored_file_objects", table => table.HasCheckConstraint(
                "ck_stored_file_objects_values",
                "size_bytes >= 0 AND length(content_type) > 0 AND length(blob_container) > 0 AND length(blob_key) > 0 AND sha256_hash ~ '^[0-9a-f]{64}$' AND scan_status IN ('Pending', 'Clean', 'Infected', 'Failed') AND ((scan_status = 'Pending' AND scanned_at IS NULL) OR (scan_status <> 'Pending' AND scanned_at IS NOT NULL))"));
            entity.HasKey(fileObject => fileObject.Id);
            entity.Property(fileObject => fileObject.Id).HasColumnName("id");
            entity.Property(fileObject => fileObject.BlobContainer).HasColumnName("blob_container").HasMaxLength(63).IsRequired();
            entity.Property(fileObject => fileObject.BlobKey).HasColumnName("blob_key").HasMaxLength(1024).IsRequired();
            entity.Property(fileObject => fileObject.ContentType).HasColumnName("content_type").HasMaxLength(255).IsRequired();
            entity.Property(fileObject => fileObject.SizeBytes).HasColumnName("size_bytes").IsRequired();
            entity.Property(fileObject => fileObject.Sha256Hash).HasColumnName("sha256_hash").HasMaxLength(64).IsRequired();
            entity.Property(fileObject => fileObject.ScanStatus).HasColumnName("scan_status").HasConversion<string>().HasMaxLength(16).IsRequired();
            entity.Property(fileObject => fileObject.ScannedAt).HasColumnName("scanned_at");
            entity.Property(fileObject => fileObject.CreatedAt).HasColumnName("created_at").IsRequired();
            entity.HasIndex(fileObject => fileObject.Sha256Hash);
        });

        modelBuilder.Entity<RepositoryFile>(entity =>
        {
            entity.ToTable("repository_files", table => table.HasCheckConstraint(
                "ck_repository_files_display_name",
                "length(display_name) BETWEEN 1 AND 255")
                .HasCheckConstraint(
                    "ck_repository_files_visibility",
                    "(visibility_scope IS NULL AND visibility_department_id IS NULL) OR (visibility_scope = 'Everyone' AND visibility_department_id IS NULL) OR (visibility_scope = 'Department' AND visibility_department_id IS NOT NULL) OR (visibility_scope = 'AdministrationCommittee' AND visibility_department_id IS NULL) OR (visibility_scope = 'CEOOnly' AND visibility_department_id IS NULL)"));
            entity.HasKey(file => file.Id);
            entity.Property(file => file.Id).HasColumnName("id");
            entity.Property(file => file.DisplayName).HasColumnName("display_name").HasMaxLength(255).IsRequired();
            entity.Property(file => file.Description).HasColumnName("description").HasMaxLength(4000);
            entity.Property(file => file.OwnerEmployeeId).HasColumnName("owner_employee_id");
            entity.Property(file => file.CurrentVersionId).HasColumnName("current_version_id");
            entity.Property(file => file.VisibilityScope).HasColumnName("visibility_scope").HasConversion<string>().HasMaxLength(32);
            entity.Property(file => file.VisibilityDepartmentId).HasColumnName("visibility_department_id");
            entity.Property(file => file.CreatedAt).HasColumnName("created_at").IsRequired();
            entity.Property(file => file.UpdatedAt).HasColumnName("updated_at").IsRequired();
            entity.Property(file => file.ArchivedAt).HasColumnName("archived_at");
            entity.Property(file => file.ArchivedByEmployeeId).HasColumnName("archived_by_employee_id");
            entity.Property(file => file.RowVersion).HasColumnName("row_version").IsConcurrencyToken().HasDefaultValue(1L);
            entity.HasOne<Employee>().WithMany().HasForeignKey(file => file.OwnerEmployeeId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Employee>().WithMany().HasForeignKey(file => file.ArchivedByEmployeeId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Department>().WithMany().HasForeignKey(file => file.VisibilityDepartmentId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(file => file.CurrentVersion)
                .WithMany()
                .HasForeignKey(file => new { file.Id, file.CurrentVersionId })
                .HasPrincipalKey(version => new { version.RepositoryFileId, version.Id })
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(file => new { file.ArchivedAt, file.OwnerEmployeeId });
            entity.HasIndex(file => new { file.VisibilityDepartmentId, file.ArchivedAt });
            entity.HasIndex(file => new { file.VisibilityScope, file.VisibilityDepartmentId, file.ArchivedAt });
        });

        modelBuilder.Entity<RepositoryFileVersion>(entity =>
        {
            entity.ToTable("repository_file_versions", table => table.HasCheckConstraint(
                "ck_repository_file_versions_number",
                "version_number > 0"));
            entity.HasKey(version => version.Id);
            entity.Property(version => version.Id).HasColumnName("id");
            entity.Property(version => version.RepositoryFileId).HasColumnName("repository_file_id");
            entity.Property(version => version.VersionNumber).HasColumnName("version_number");
            entity.Property(version => version.StoredFileObjectId).HasColumnName("stored_file_object_id");
            entity.Property(version => version.OriginalFileName).HasColumnName("original_file_name").HasMaxLength(255).IsRequired();
            entity.Property(version => version.UploadedByEmployeeId).HasColumnName("uploaded_by_employee_id");
            entity.Property(version => version.UploadedAt).HasColumnName("uploaded_at").IsRequired();
            entity.HasAlternateKey(version => new { version.RepositoryFileId, version.Id });
            entity.HasOne(version => version.RepositoryFile).WithMany().HasForeignKey(version => version.RepositoryFileId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(version => version.StoredFileObject).WithMany().HasForeignKey(version => version.StoredFileObjectId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Employee>().WithMany().HasForeignKey(version => version.UploadedByEmployeeId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(version => new { version.RepositoryFileId, version.VersionNumber }).IsUnique();
            entity.HasIndex(version => new { version.RepositoryFileId, version.UploadedAt });
        });

        modelBuilder.Entity<RepositoryFileAccessAuditEvent>(entity =>
        {
            entity.ToTable("repository_file_access_audit_events", table => table.HasCheckConstraint(
                "ck_repository_file_access_audit_outcome",
                "outcome IN ('Succeeded', 'Denied', 'NotClean', 'NotFound')"));
            entity.HasKey(audit => audit.Id);
            entity.Property(audit => audit.Id).HasColumnName("id");
            entity.Property(audit => audit.RepositoryFileId).HasColumnName("repository_file_id");
            entity.Property(audit => audit.RepositoryFileVersionId).HasColumnName("repository_file_version_id");
            entity.Property(audit => audit.ActorEmployeeId).HasColumnName("actor_employee_id");
            entity.Property(audit => audit.Outcome).HasColumnName("outcome").HasConversion<string>().HasMaxLength(16).IsRequired();
            entity.Property(audit => audit.CorrelationId).HasColumnName("correlation_id");
            entity.Property(audit => audit.AccessedAt).HasColumnName("accessed_at").IsRequired();
            entity.HasOne<RepositoryFile>().WithMany().HasForeignKey(audit => audit.RepositoryFileId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<RepositoryFileVersion>().WithMany().HasForeignKey(audit => audit.RepositoryFileVersionId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Employee>().WithMany().HasForeignKey(audit => audit.ActorEmployeeId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(audit => new { audit.RepositoryFileId, audit.AccessedAt });
            entity.HasIndex(audit => new { audit.ActorEmployeeId, audit.AccessedAt });
        });
    }
}
