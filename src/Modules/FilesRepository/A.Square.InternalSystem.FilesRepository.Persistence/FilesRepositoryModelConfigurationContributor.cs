using A.Square.InternalSystem.FilesRepository.Domain;
using A.Square.InternalSystem.Persistence.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalSystem.FilesRepository.Persistence;

public sealed class FilesRepositoryModelConfigurationContributor : IInternalModelConfigurationContributor
{
    public void Configure(ModelBuilder modelBuilder)
    {
        ConfigureRepositoryFiles(modelBuilder.Entity<RepositoryFile>());
        ConfigureVersions(modelBuilder.Entity<RepositoryFileVersion>());
        ConfigureAccessAudit(modelBuilder.Entity<RepositoryFileAccessAuditEvent>());
        ConfigureExternalLinks(modelBuilder.Entity<RepositoryExternalLink>());
    }

    private static void ConfigureRepositoryFiles(EntityTypeBuilder<RepositoryFile> entity)
    {
        entity.ToTable("repository_files", table =>
        {
            table.HasCheckConstraint(
                "ck_repository_files_display_name",
                "display_name = btrim(display_name, E' \\t\\n\\r') AND char_length(display_name) BETWEEN 1 AND 255");
            table.HasCheckConstraint(
                "ck_repository_files_description",
                "description IS NULL OR (description = btrim(description, E' \\t\\n\\r') AND char_length(description) BETWEEN 1 AND 4000)");
            table.HasCheckConstraint(
                "ck_repository_files_archive_pair",
                """
                (archived_at IS NULL AND archived_by_employee_id IS NULL)
                OR
                (archived_at IS NOT NULL AND archived_by_employee_id IS NOT NULL)
                """);
            table.HasCheckConstraint(
                "ck_repository_files_timestamp_chronology",
                """
                updated_at >= created_at
                AND (archived_at IS NULL OR archived_at >= created_at)
                AND (archived_at IS NULL OR updated_at >= archived_at)
                """);
            table.HasCheckConstraint(
                "ck_repository_files_visibility_department_pair",
                """
                (visibility_channel = 'Department' AND visibility_department_id IS NOT NULL)
                OR
                (visibility_channel <> 'Department' AND visibility_department_id IS NULL)
                """);
        });
        entity.HasKey(file => file.Id).HasName("pk_repository_files");
        entity.Property(file => file.DisplayName).HasMaxLength(255).IsRequired();
        entity.Property(file => file.Description).HasMaxLength(4000);
        entity.Property(file => file.RowVersion).IsConcurrencyToken().IsRequired();
        entity.Property(file => file.VisibilityChannel).HasConversion<string>().HasMaxLength(32).IsRequired();
        entity.Ignore(file => file.IsArchived);
        entity.Ignore(file => file.Versions);
        entity.HasOne(file => file.CurrentVersion)
            .WithMany()
            .HasForeignKey(file => new { file.Id, file.CurrentVersionId })
            .HasPrincipalKey(version => new { version.RepositoryFileId, version.Id })
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_repository_files_current_version");
        entity.HasIndex(file => new { file.ArchivedAt, file.UpdatedAt })
            .HasDatabaseName("ix_repository_files_archived_at_updated_at");
        entity.HasIndex(file => new { file.OwnerEmployeeId, file.ArchivedAt })
            .HasDatabaseName("ix_repository_files_owner_archived_at");
        entity.HasIndex(file => file.ArchivedByEmployeeId)
            .HasDatabaseName("ix_repository_files_archived_by_employee_id");
        entity.HasIndex(file => new { file.VisibilityChannel, file.VisibilityDepartmentId })
            .HasDatabaseName("ix_repository_files_visibility_channel_department_id");
    }

    private static void ConfigureVersions(EntityTypeBuilder<RepositoryFileVersion> entity)
    {
        entity.ToTable("repository_file_versions", table =>
        {
            table.HasCheckConstraint(
                "ck_repository_file_versions_number",
                "version_number > 0");
            table.HasCheckConstraint(
                "ck_repository_file_versions_original_name",
                "length(btrim(original_file_name, E' \\t\\n\\r')) BETWEEN 1 AND 255");
        });
        entity.HasKey(version => version.Id).HasName("pk_repository_file_versions");
        entity.Property(version => version.OriginalFileName).HasMaxLength(255).IsRequired();
        entity.HasAlternateKey(version => new { version.RepositoryFileId, version.Id })
            .HasName("ak_repository_file_versions_file_id");
        entity.HasIndex(version => new { version.RepositoryFileId, version.VersionNumber })
            .IsUnique()
            .HasDatabaseName("ux_repository_file_versions_number");
        entity.HasIndex(version => version.StoredFileObjectId)
            .IsUnique()
            .HasDatabaseName("ux_repository_file_versions_stored_object");
        entity.HasIndex(version => new { version.RepositoryFileId, version.UploadedAt })
            .HasDatabaseName("ix_repository_file_versions_file_uploaded_at");
        entity.HasIndex(version => version.UploadedByEmployeeId)
            .HasDatabaseName("ix_repository_file_versions_uploaded_by_employee_id");
        // FK to repository_files is enforced only in PostgreSQL as DEFERRABLE so EF can insert
        // version + logical file together without a client-side circular dependency.
        entity.Ignore(version => version.RepositoryFile);
    }

    private static void ConfigureAccessAudit(EntityTypeBuilder<RepositoryFileAccessAuditEvent> entity)
    {
        entity.ToTable("repository_file_access_audit_events", table =>
        {
            table.HasCheckConstraint(
                "ck_repository_file_access_audit_outcome",
                "outcome IN ('Succeeded', 'Denied', 'NotClean', 'NotFound')");
        });
        entity.HasKey(audit => audit.Id).HasName("pk_repository_file_access_audit_events");
        entity.Property(audit => audit.Outcome).HasMaxLength(16).IsRequired();
        entity.HasIndex(audit => new { audit.RepositoryFileId, audit.AccessedAt })
            .HasDatabaseName("ix_repository_file_access_audit_file_accessed_at");
        entity.HasIndex(audit => new { audit.ActorEmployeeId, audit.AccessedAt })
            .HasDatabaseName("ix_repository_file_access_audit_actor_accessed_at");
        entity.HasIndex(audit => audit.RepositoryFileVersionId)
            .HasDatabaseName("ix_repository_file_access_audit_version_id");
        entity.HasOne<RepositoryFile>()
            .WithMany()
            .HasForeignKey(audit => audit.RepositoryFileId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_repository_file_access_audit_file");
        entity.HasOne<RepositoryFileVersion>()
            .WithMany()
            .HasForeignKey(audit => audit.RepositoryFileVersionId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_repository_file_access_audit_version");
    }

    private static void ConfigureExternalLinks(EntityTypeBuilder<RepositoryExternalLink> entity)
    {
        entity.ToTable("repository_external_links", table =>
        {
            table.HasCheckConstraint(
                "ck_repository_external_links_display_name",
                "display_name = btrim(display_name, E' \\t\\n\\r') AND char_length(display_name) BETWEEN 1 AND 255");
            table.HasCheckConstraint(
                "ck_repository_external_links_url",
                "url = btrim(url, E' \\t\\n\\r') AND char_length(url) BETWEEN 1 AND 2048");
            table.HasCheckConstraint(
                "ck_repository_external_links_description",
                "description IS NULL OR (description = btrim(description, E' \\t\\n\\r') AND char_length(description) BETWEEN 1 AND 4000)");
            table.HasCheckConstraint(
                "ck_repository_external_links_archive_pair",
                """
                (archived_at IS NULL AND archived_by_employee_id IS NULL)
                OR
                (archived_at IS NOT NULL AND archived_by_employee_id IS NOT NULL)
                """);
            table.HasCheckConstraint(
                "ck_repository_external_links_timestamp_chronology",
                """
                updated_at >= created_at
                AND (archived_at IS NULL OR archived_at >= created_at)
                AND (archived_at IS NULL OR updated_at >= archived_at)
                """);
            table.HasCheckConstraint(
                "ck_repository_external_links_visibility_department_pair",
                """
                (visibility_channel = 'Department' AND visibility_department_id IS NOT NULL)
                OR
                (visibility_channel <> 'Department' AND visibility_department_id IS NULL)
                """);
        });
        entity.HasKey(link => link.Id).HasName("pk_repository_external_links");
        entity.Property(link => link.DisplayName).HasMaxLength(255).IsRequired();
        entity.Property(link => link.Url).HasMaxLength(2048).IsRequired();
        entity.Property(link => link.Description).HasMaxLength(4000);
        entity.Property(link => link.RowVersion).IsConcurrencyToken().IsRequired();
        entity.Property(link => link.Kind).HasConversion<string>().HasMaxLength(16).IsRequired();
        entity.Property(link => link.VisibilityChannel).HasConversion<string>().HasMaxLength(32).IsRequired();
        entity.Ignore(link => link.IsArchived);
        entity.HasIndex(link => new { link.ArchivedAt, link.UpdatedAt })
            .HasDatabaseName("ix_repository_external_links_archived_at_updated_at");
        entity.HasIndex(link => new { link.OwnerEmployeeId, link.ArchivedAt })
            .HasDatabaseName("ix_repository_external_links_owner_archived_at");
        entity.HasIndex(link => link.ArchivedByEmployeeId)
            .HasDatabaseName("ix_repository_external_links_archived_by_employee_id");
        entity.HasIndex(link => new { link.VisibilityChannel, link.VisibilityDepartmentId })
            .HasDatabaseName("ix_repository_external_links_visibility_channel_department_id");
    }
}
