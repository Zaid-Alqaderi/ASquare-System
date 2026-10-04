using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Website.Content.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalSystem.Website.Content.Persistence;

public sealed class LegalDocumentRevisionConfiguration : IEntityTypeConfiguration<LegalDocumentRevision>
{
    public void Configure(EntityTypeBuilder<LegalDocumentRevision> builder)
    {
        builder.ToTable("legal_document_revisions", "internal");

        builder.HasKey(revision => revision.Id);

        builder.Property(revision => revision.Id)
            .HasColumnName("id");

        builder.Property(revision => revision.LegalDocumentId)
            .HasColumnName("legal_document_id")
            .IsRequired();

        builder.Property(revision => revision.SchemaVersion)
            .HasColumnName("schema_version")
            .IsRequired();

        builder.Property(revision => revision.ContentChecksum)
            .HasColumnName("content_checksum")
            .HasMaxLength(128)
            .IsRequired();

        builder.Property(revision => revision.Eyebrow)
            .HasColumnName("eyebrow")
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(revision => revision.Title)
            .HasColumnName("title")
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(revision => revision.Introduction)
            .HasColumnName("introduction")
            .HasMaxLength(2000)
            .IsRequired();

        builder.Property(revision => revision.LastUpdatedLabel)
            .HasColumnName("last_updated_label")
            .HasMaxLength(100)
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

        builder.HasOne<LegalDocument>()
            .WithMany()
            .HasForeignKey(revision => revision.LegalDocumentId)
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired();

        builder.HasAlternateKey(revision => new { revision.LegalDocumentId, revision.Id })
            .HasName("ak_legal_document_revisions_legal_document_id_id");

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "ck_legal_document_revisions_schema_version",
                WebsiteContentSchemaConstraints.SchemaVersionAtLeastOne);
            table.HasCheckConstraint(
                "ck_legal_document_revisions_title_nonempty",
                "length(btrim(title)) > 0");
        });
    }
}
