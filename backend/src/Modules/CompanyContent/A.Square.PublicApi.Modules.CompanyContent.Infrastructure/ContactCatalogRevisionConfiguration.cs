using A.Square.PublicApi.Modules.CompanyContent.Domain;
using A.Square.PublicApi.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.PublicApi.Modules.CompanyContent.Infrastructure;

internal sealed class ContactCatalogRevisionConfiguration : IEntityTypeConfiguration<ContactCatalogRevision>
{
    public void Configure(EntityTypeBuilder<ContactCatalogRevision> builder)
    {
        builder.ToTable("contact_catalog_revisions");

        builder.HasKey(revision => revision.Id);

        builder.Property(revision => revision.Id)
            .HasColumnName("id");

        builder.Property(revision => revision.ContactCatalogId)
            .HasColumnName("contact_catalog_id")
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

        builder.HasOne<ContactCatalog>()
            .WithMany()
            .HasForeignKey(revision => revision.ContactCatalogId)
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired();

        builder.HasAlternateKey(revision => new { revision.ContactCatalogId, revision.Id })
            .HasName("ak_contact_catalog_revisions_contact_catalog_id_id");

        builder.ToTable(table =>
            table.HasCheckConstraint(
                "ck_contact_catalog_revisions_schema_version",
                ContentSchemaConstraints.SchemaVersionAtLeastOne));
    }
}
