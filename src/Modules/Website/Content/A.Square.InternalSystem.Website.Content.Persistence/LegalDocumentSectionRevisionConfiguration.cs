using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Website.Content.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalSystem.Website.Content.Persistence;

public sealed class LegalDocumentSectionRevisionConfiguration
    : IEntityTypeConfiguration<LegalDocumentSectionRevision>
{
    public void Configure(EntityTypeBuilder<LegalDocumentSectionRevision> builder)
    {
        builder.ToTable("legal_document_section_revisions", "internal");

        builder.HasKey(section => section.Id);

        builder.Property(section => section.Id)
            .HasColumnName("id");

        builder.Property(section => section.LegalDocumentRevisionId)
            .HasColumnName("legal_document_revision_id")
            .IsRequired();

        builder.Property(section => section.Title)
            .HasColumnName("title")
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(section => section.DisplayOrder)
            .HasColumnName("display_order")
            .IsRequired();

        builder.HasOne<LegalDocumentRevision>()
            .WithMany()
            .HasForeignKey(section => section.LegalDocumentRevisionId)
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired();

        builder.HasIndex(section => new { section.LegalDocumentRevisionId, section.DisplayOrder })
            .IsUnique()
            .HasDatabaseName("ux_legal_document_section_revisions_revision_display_order");

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "ck_legal_document_section_revisions_title_nonempty",
                "length(btrim(title)) > 0");
            table.HasCheckConstraint(
                "ck_legal_document_section_revisions_display_order",
                WebsiteContentSchemaConstraints.DisplayOrderBounds);
        });
    }
}
