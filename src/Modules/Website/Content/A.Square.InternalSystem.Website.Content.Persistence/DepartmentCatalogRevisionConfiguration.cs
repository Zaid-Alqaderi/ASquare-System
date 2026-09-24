using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Website.Content.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalSystem.Website.Content.Persistence;

public sealed class DepartmentCatalogRevisionConfiguration : IEntityTypeConfiguration<DepartmentCatalogRevision>
{
    public void Configure(EntityTypeBuilder<DepartmentCatalogRevision> builder)
    {
        builder.ToTable("department_catalog_revisions", "internal");

        builder.HasKey(revision => revision.Id);

        builder.Property(revision => revision.Id)
            .HasColumnName("id");

        builder.Property(revision => revision.DepartmentCatalogId)
            .HasColumnName("department_catalog_id")
            .IsRequired();

        builder.Property(revision => revision.SchemaVersion)
            .HasColumnName("schema_version")
            .IsRequired();

        builder.Property(revision => revision.ContentChecksum)
            .HasColumnName("content_checksum")
            .HasMaxLength(128)
            .IsRequired();

        builder.Property(revision => revision.CreatedAt)
            .HasColumnName("created_at")
            .IsRequired();

        builder.Property(revision => revision.CreatedByTenantId)
            .HasColumnName("created_by_tenant_id")
            .IsRequired(false);

        builder.Property(revision => revision.CreatedByObjectId)
            .HasColumnName("created_by_object_id")
            .IsRequired(false);

        builder.HasOne<DepartmentCatalog>()
            .WithMany()
            .HasForeignKey(revision => revision.DepartmentCatalogId)
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired();

        builder.HasAlternateKey(revision => new { revision.DepartmentCatalogId, revision.Id })
            .HasName("ak_department_catalog_revisions_department_catalog_id_id");

        builder.ToTable(table =>
            table.HasCheckConstraint(
                "ck_department_catalog_revisions_schema_version",
                WebsiteContentSchemaConstraints.SchemaVersionAtLeastOne));
    }
}
