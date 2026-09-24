using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Website.Content.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalSystem.Website.Content.Persistence;

public sealed class ContactPageContentConfiguration : IEntityTypeConfiguration<ContactPageContent>
{
    public void Configure(EntityTypeBuilder<ContactPageContent> builder)
    {
        builder.ToTable("contact_page_content", "internal");

        builder.HasKey(content => content.Id);

        builder.Property(content => content.Id)
            .HasColumnName("id");

        builder.Property(content => content.SingletonKey)
            .HasColumnName("singleton_key")
            .HasDefaultValue((short)1)
            .IsRequired();

        builder.Property(content => content.ActiveDraftRevisionId)
            .HasColumnName("active_draft_revision_id")
            .IsRequired(false);

        builder.Property(content => content.PublishedRevisionId)
            .HasColumnName("published_revision_id")
            .IsRequired(false);

        builder.Property(content => content.PublishedEventId)
            .HasColumnName("published_event_id")
            .IsRequired(false);

        builder.Property(content => content.IsArchived)
            .HasColumnName("is_archived")
            .HasDefaultValue(false)
            .IsRequired();

        builder.Property(content => content.RowVersion)
            .HasColumnName("row_version")
            .HasDefaultValue(0L)
            .IsConcurrencyToken()
            .IsRequired();

        builder.Property(content => content.CreatedAt)
            .HasColumnName("created_at")
            .IsRequired();

        builder.Property(content => content.UpdatedAt)
            .HasColumnName("updated_at")
            .IsRequired();

        builder.HasIndex(content => content.SingletonKey)
            .IsUnique()
            .HasDatabaseName("ux_contact_page_content_singleton_key");

        builder.HasOne(content => content.ActiveDraftRevision)
            .WithMany()
            .HasForeignKey(content => new { content.Id, content.ActiveDraftRevisionId })
            .HasPrincipalKey(revision => new { revision.ContactPageContentId, revision.Id })
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired(false)
            .HasConstraintName("fk_contact_page_content_active_draft_revision");

        builder.HasOne(content => content.PublishedRevision)
            .WithMany()
            .HasForeignKey(content => new { content.Id, content.PublishedRevisionId })
            .HasPrincipalKey(revision => new { revision.ContactPageContentId, revision.Id })
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired(false)
            .HasConstraintName("fk_contact_page_content_published_revision");

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "ck_contact_page_content_singleton_key",
                "singleton_key = 1");
            table.HasCheckConstraint(
                "ck_contact_page_content_published_pointers_paired",
                WebsiteContentSchemaConstraints.PublishedPointersPaired);
        });
    }
}
