using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Website.Content.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalSystem.Website.Content.Persistence;

public sealed class LegalDocumentParagraphRevisionConfiguration
    : IEntityTypeConfiguration<LegalDocumentParagraphRevision>
{
    public void Configure(EntityTypeBuilder<LegalDocumentParagraphRevision> builder)
    {
        builder.ToTable("legal_document_paragraph_revisions", "internal");

        builder.HasKey(paragraph => paragraph.Id);

        builder.Property(paragraph => paragraph.Id)
            .HasColumnName("id");

        builder.Property(paragraph => paragraph.LegalDocumentSectionRevisionId)
            .HasColumnName("legal_document_section_revision_id")
            .IsRequired();

        builder.Property(paragraph => paragraph.Text)
            .HasColumnName("text")
            .HasMaxLength(4000)
            .IsRequired();

        builder.Property(paragraph => paragraph.DisplayOrder)
            .HasColumnName("display_order")
            .IsRequired();

        builder.HasOne<LegalDocumentSectionRevision>()
            .WithMany()
            .HasForeignKey(paragraph => paragraph.LegalDocumentSectionRevisionId)
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired();

        builder.HasIndex(paragraph => new { paragraph.LegalDocumentSectionRevisionId, paragraph.DisplayOrder })
            .IsUnique()
            .HasDatabaseName("ux_legal_document_paragraph_revisions_section_display_order");

        builder.ToTable(table =>
            table.HasCheckConstraint(
                "ck_legal_document_paragraph_revisions_text_nonempty",
                "length(btrim(text)) > 0"));
    }
}
