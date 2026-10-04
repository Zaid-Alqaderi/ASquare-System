using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Website.Content.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalSystem.Website.Content.Persistence;

public sealed class ContactPageContentRevisionConfiguration
    : IEntityTypeConfiguration<ContactPageContentRevision>
{
    public void Configure(EntityTypeBuilder<ContactPageContentRevision> builder)
    {
        builder.ToTable("contact_page_content_revisions", "internal");

        builder.HasKey(revision => revision.Id);

        builder.Property(revision => revision.Id)
            .HasColumnName("id");

        builder.Property(revision => revision.ContactPageContentId)
            .HasColumnName("contact_page_content_id")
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

        builder.HasOne<ContactPageContent>()
            .WithMany()
            .HasForeignKey(revision => revision.ContactPageContentId)
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired();

        builder.HasAlternateKey(revision => new { revision.ContactPageContentId, revision.Id })
            .HasName("ak_contact_page_content_revisions_contact_page_content_id_id");

        builder.ToTable(table =>
            table.HasCheckConstraint(
                "ck_contact_page_content_revisions_schema_version",
                WebsiteContentSchemaConstraints.SchemaVersionAtLeastOne));
    }
}
