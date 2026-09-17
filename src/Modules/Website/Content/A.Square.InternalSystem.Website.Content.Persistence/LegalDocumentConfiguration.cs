using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Website.Content.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalSystem.Website.Content.Persistence;

public sealed class LegalDocumentConfiguration : IEntityTypeConfiguration<LegalDocument>
{
    public void Configure(EntityTypeBuilder<LegalDocument> builder)
    {
        builder.ToTable("legal_documents", "internal");

        builder.HasKey(document => document.Id);

        builder.Property(document => document.Id)
            .HasColumnName("id");

        builder.Property(document => document.Kind)
            .HasColumnName("kind")
            .HasMaxLength(40)
            .IsRequired();

        builder.Property(document => document.IsPublished)
            .HasColumnName("is_published")
            .IsRequired();

        builder.Property(document => document.ActiveDraftRevisionId)
            .HasColumnName("active_draft_revision_id")
            .IsRequired(false);

        builder.Property(document => document.PublishedRevisionId)
            .HasColumnName("published_revision_id")
            .IsRequired(false);

        builder.Property(document => document.PublishedEventId)
            .HasColumnName("published_event_id")
            .IsRequired(false);

        builder.Property(document => document.IsArchived)
            .HasColumnName("is_archived")
            .HasDefaultValue(false)
            .IsRequired();

        builder.Property(document => document.RowVersion)
            .HasColumnName("row_version")
            .HasDefaultValue(0L)
            .IsConcurrencyToken()
            .IsRequired();

        builder.Property(document => document.CreatedAt)
            .HasColumnName("created_at")
            .IsRequired();

        builder.Property(document => document.UpdatedAt)
            .HasColumnName("updated_at")
            .IsRequired();

        builder.HasIndex(document => document.Kind)
            .IsUnique()
            .HasDatabaseName("ux_legal_documents_kind");

        builder.HasOne(document => document.ActiveDraftRevision)
            .WithMany()
            .HasForeignKey(document => new { document.Id, document.ActiveDraftRevisionId })
            .HasPrincipalKey(revision => new { revision.LegalDocumentId, revision.Id })
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired(false)
            .HasConstraintName("fk_legal_documents_active_draft_revision");

        builder.HasOne(document => document.PublishedRevision)
            .WithMany()
            .HasForeignKey(document => new { document.Id, document.PublishedRevisionId })
            .HasPrincipalKey(revision => new { revision.LegalDocumentId, revision.Id })
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired(false)
            .HasConstraintName("fk_legal_documents_published_revision");

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "ck_legal_documents_kind",
                "kind IN ('Privacy', 'TermsAndConditions', 'PoliciesAndTerms')");
            table.HasCheckConstraint(
                "ck_legal_documents_published_pointers_paired",
                WebsiteContentSchemaConstraints.PublishedPointersPaired);
        });
    }
}
