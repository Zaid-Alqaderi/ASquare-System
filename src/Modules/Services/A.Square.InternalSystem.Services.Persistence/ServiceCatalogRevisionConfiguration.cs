using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Services.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalSystem.Services.Persistence;

public sealed class ServiceCatalogRevisionConfiguration : IEntityTypeConfiguration<ServiceCatalogRevision>
{
    public void Configure(EntityTypeBuilder<ServiceCatalogRevision> builder)
    {
        builder.ToTable("service_catalog_revisions", "internal");

        builder.HasKey(revision => revision.Id);

        builder.Property(revision => revision.Id)
            .HasColumnName("id");

        builder.Property(revision => revision.ServiceCatalogId)
            .HasColumnName("service_catalog_id")
            .IsRequired();

        builder.Property(revision => revision.DepartmentId)
            .HasColumnName("department_id")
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

        builder.HasOne<ServiceCatalog>()
            .WithMany()
            .HasForeignKey(revision => new { revision.ServiceCatalogId, revision.DepartmentId })
            .HasPrincipalKey(catalog => new { catalog.Id, catalog.DepartmentId })
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired()
            .HasConstraintName("fk_service_catalog_revisions_catalog_department");

        builder.HasAlternateKey(revision => new { revision.ServiceCatalogId, revision.Id })
            .HasName("ak_service_catalog_revisions_service_catalog_id_id");

        builder.HasAlternateKey(revision => new { revision.Id, revision.DepartmentId })
            .HasName("ak_service_catalog_revisions_id_department_id");

        builder.ToTable(table =>
            table.HasCheckConstraint(
                "ck_service_catalog_revisions_schema_version",
                WebsiteContentSchemaConstraints.SchemaVersionAtLeastOne));
    }
}
