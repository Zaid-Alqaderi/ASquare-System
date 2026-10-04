using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Website.Content.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalSystem.Website.Content.Persistence;

public sealed class ContactPageSectionRevisionConfiguration
    : IEntityTypeConfiguration<ContactPageSectionRevision>
{
    public void Configure(EntityTypeBuilder<ContactPageSectionRevision> builder)
    {
        builder.ToTable("contact_page_section_revisions", "internal");

        builder.HasKey(section => section.Id);

        builder.Property(section => section.Id)
            .HasColumnName("id");

        builder.Property(section => section.ContactPageContentRevisionId)
            .HasColumnName("contact_page_content_revision_id")
            .IsRequired();

        builder.Property(section => section.SectionKind)
            .HasColumnName("section_kind")
            .HasMaxLength(40)
            .IsRequired();

        builder.Property(section => section.Badge)
            .HasColumnName("badge")
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(section => section.Title)
            .HasColumnName("title")
            .HasMaxLength(500)
            .IsRequired();

        builder.Property(section => section.Subtitle)
            .HasColumnName("subtitle")
            .HasMaxLength(8000)
            .IsRequired();

        builder.Property(section => section.CtaLabel)
            .HasColumnName("cta_label")
            .HasMaxLength(200);

        builder.Property(section => section.BookingTitle)
            .HasColumnName("booking_title")
            .HasMaxLength(500);

        builder.Property(section => section.BookingDescription)
            .HasColumnName("booking_description")
            .HasMaxLength(8000);

        builder.Property(section => section.DisplayOrder)
            .HasColumnName("display_order")
            .IsRequired();

        builder.HasOne<ContactPageContentRevision>()
            .WithMany()
            .HasForeignKey(section => section.ContactPageContentRevisionId)
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired();

        builder.HasIndex(section => new { section.ContactPageContentRevisionId, section.DisplayOrder })
            .IsUnique()
            .HasDatabaseName("ux_contact_page_section_revisions_revision_display_order");

        builder.HasIndex(section => new { section.ContactPageContentRevisionId, section.SectionKind })
            .IsUnique()
            .HasDatabaseName("ux_contact_page_section_revisions_revision_section_kind");

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "ck_contact_page_section_revisions_section_kind",
                "section_kind IN ('Hero', 'ServicePath', 'CareerPath', 'GeneralMeeting')");
            table.HasCheckConstraint(
                "ck_contact_page_section_revisions_title_nonempty",
                "length(btrim(title)) > 0");
            table.HasCheckConstraint(
                "ck_contact_page_section_revisions_display_order",
                WebsiteContentSchemaConstraints.DisplayOrderBounds);
        });
    }
}
